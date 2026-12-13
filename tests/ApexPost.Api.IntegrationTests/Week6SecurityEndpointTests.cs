using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApexPost.Api.IntegrationTests.Infrastructure;
using ApexPost.Domain;
using ApexPost.Infrastructure;
using ApexPost.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ApexPost.Api.IntegrationTests;

/// <summary>
/// Week 6 security fixes through the real pipeline: scan-history IDOR (B-03), security headers (B-06),
/// staff login for the admin panel (401 / 403 / 200, no user enumeration) and the Admin status correction.
/// </summary>
public sealed class Week6SecurityEndpointTests(ApiTestHost host) : IClassFixture<ApiTestHost>
{
    private const string Admin = "Admin";
    private const string AdminEmail = "week6.admin@apexpost.local";
    private const string ClerkEmail = "week6.clerk@apexpost.local";
    private const string Password = "Week6-Test-Only-Password!";

    [Fact]
    public async Task GetScanHistory_AsAnotherCourier_DoesNotExposeTheirScans()
    {
        // Arrange: courier-demo-01 uploads a delivery scan with a signature in Notes
        using var admin = host.CreateClientAs(Admin);
        (await admin.PostAsJsonAsync("api/v2/shipments", NewShipment("APX-46000001"))).EnsureSuccessStatusCode();
        using var owner = host.CreateClientAs("Courier:courier-demo-01");
        var upload = new { scans = new[] { new { scanId = "scan::6a1f0c2e-1d2b-4c3d-8e4f-5a6b7c8d9e01", scanType = "Pickup",
            courierId = "courier-demo-01", location = "Springfield Depot", scannedAtUtc = DateTime.UtcNow.AddMinutes(-5) } } };
        (await owner.PostAsJsonAsync("api/v2/shipments/APX-46000001/scans", upload)).EnsureSuccessStatusCode();
        using var attacker = host.CreateClientAs("Courier:courier-other-99");

        // Act: the classic IDOR, same URL with a different identity
        using var history = await attacker.GetFromJsonAsync<JsonDocument>("api/v2/shipments/APX-46000001/scans");
        using var adminView = await admin.GetFromJsonAsync<JsonDocument>("api/v2/shipments/APX-46000001/scans");

        // Assert
        Assert.Equal(0, history!.RootElement.GetProperty("scans").GetArrayLength());
        Assert.Equal(1, adminView!.RootElement.GetProperty("scans").GetArrayLength());
    }

    [Fact]
    public async Task AnyApiResponse_CarriesSecurityHeadersAndNoServerHeader()
    {
        // Arrange
        using var client = host.CreateClientAs(null);

        // Act
        using var response = await client.GetAsync("api/v2/shipments");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("nosniff", string.Join(",", response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Contains("default-src 'none'", string.Join(",", response.Headers.GetValues("Content-Security-Policy")));
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString() ?? string.Empty);
        Assert.True(response.Headers.Contains("X-Correlation-Id"));
    }

    [Fact]
    public async Task Login_UnknownEmailAndWrongPassword_GiveTheSame401()
    {
        // Arrange
        await SeedStaffAsync();
        using var client = host.CreateClientAs(null);

        // Act
        using var unknown = await client.PostAsJsonAsync("api/v2/auth/login", new { email = "nobody@apexpost.local", password = Password });
        using var wrong = await client.PostAsJsonAsync("api/v2/auth/login", new { email = AdminEmail, password = "not-the-password" });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        var first = await unknown.Content.ReadFromJsonAsync<JsonElement>();
        var second = await wrong.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(first.GetProperty("detail").GetString(), second.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Login_Administrator_Returns200WithAdminToken()
    {
        // Arrange
        await SeedStaffAsync();
        using var client = host.CreateClientAs(null);

        // Act
        using var response = await client.PostAsJsonAsync("api/v2/auth/login", new { email = AdminEmail, password = Password });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Admin", body.GetProperty("role").GetString());
        Assert.Equal(3, body.GetProperty("accessToken").GetString()!.Split('.').Length);
        Assert.InRange(body.GetProperty("expiresIn").GetInt32(), 60, 480 * 60);
    }

    [Fact]
    public async Task Login_CounterClerk_Returns403()
    {
        // Arrange
        await SeedStaffAsync();
        using var client = host.CreateClientAs(null);

        // Act
        using var response = await client.PostAsJsonAsync("api/v2/auth/login", new { email = ClerkEmail, password = Password });

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Login_MissingPassword_Returns400ValidationProblem()
    {
        using var client = host.CreateClientAs(null);

        using var response = await client.PostAsJsonAsync("api/v2/auth/login", new { email = "not-an-email" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task PatchStatus_AsAdmin_IsAllowedForCorrections()
    {
        // Arrange
        using var admin = host.CreateClientAs(Admin);
        (await admin.PostAsJsonAsync("api/v2/shipments", NewShipment("APX-46000002"))).EnsureSuccessStatusCode();

        // Act
        using var response = await admin.PatchAsJsonAsync("api/v2/shipments/APX-46000002/status", new { status = "PickedUp" });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreateShipment_AsManager_Returns403()
    {
        using var manager = host.CreateClientAs("Manager");

        using var response = await manager.PostAsJsonAsync("api/v2/shipments", NewShipment("APX-46000003"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ListShipments_LatestScanIsTheNewestOne_WithoutLoadingEveryScan()
    {
        // Regression test for DEBUGGING-LOG.md investigation 2 (latest scan now computed per shipment in SQL).
        using var admin = host.CreateClientAs(Admin);
        (await admin.PostAsJsonAsync("api/v2/shipments", NewShipment("APX-46000004"))).EnsureSuccessStatusCode();
        using var courier = host.CreateClientAs("Courier:courier-demo-01");
        var upload = new
        {
            scans = new object[]
            {
                new { scanId = "scan::6a1f0c2e-1d2b-4c3d-8e4f-5a6b7c8d9e11", scanType = "Pickup", courierId = "courier-demo-01",
                    location = "Springfield Depot", scannedAtUtc = DateTime.UtcNow.AddMinutes(-30) },
                new { scanId = "scan::6a1f0c2e-1d2b-4c3d-8e4f-5a6b7c8d9e12", scanType = "InTransit", courierId = "courier-demo-01",
                    location = "Springfield Route 4", scannedAtUtc = DateTime.UtcNow.AddMinutes(-2) }
            }
        };
        (await courier.PostAsJsonAsync("api/v2/shipments/APX-46000004/scans", upload)).EnsureSuccessStatusCode();

        using var page = await admin.GetFromJsonAsync<JsonDocument>("api/v2/shipments?pageSize=50");

        var item = page!.RootElement.GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("trackingNumber").GetString() == "APX-46000004");
        Assert.Equal("InTransit", item.GetProperty("latestScan").GetProperty("scanType").GetString());
    }

    private async Task SeedStaffAsync()
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApexPostDbContext>();
        var passwords = new Pbkdf2PasswordService();
        if (!await db.Staff.AnyAsync(x => x.Email == AdminEmail))
        {
            db.Staff.Add(new Staff { Name = "Week 6 Admin", Email = AdminEmail, Role = StaffRole.Administrator,
                HomeBranchCode = ApiTestHost.BranchCode, Status = StaffStatus.Active, PasswordHash = passwords.Hash(Password) });
        }
        if (!await db.Staff.AnyAsync(x => x.Email == ClerkEmail))
        {
            db.Staff.Add(new Staff { Name = "Week 6 Clerk", Email = ClerkEmail, Role = StaffRole.CounterClerk,
                HomeBranchCode = ApiTestHost.BranchCode, Status = StaffStatus.Active, PasswordHash = passwords.Hash(Password) });
        }
        await db.SaveChangesAsync();
    }

    private static object NewShipment(string trackingNumber) => new
    {
        trackingNumber, weight = 2.5m, recipientName = "Alex Morgan", recipientPhone = "+44 20 7946 0958",
        recipientAddress = "100 Example Avenue", recipientCity = "Springfield"
    };
}
