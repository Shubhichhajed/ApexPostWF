using System.Security.Claims;
using ApexPost.Api.Controllers;
using ApexPost.Api.Models;
using ApexPost.Api.Security;
using ApexPost.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Moq;
using Xunit;

namespace ApexPost.UnitTests.Api;

/// <summary>
/// Regression tests for SECURITY-FINDINGS.md B-03 (IDOR): a courier could read every courier's scans for any
/// shipment by changing the tracking number. Admin and Manager still see the full history.
/// </summary>
public sealed class ScanVisibilityTests
{
    private static readonly ScanDTO[] Scans =
    [
        new() { Id = "scan::1", CourierId = "courier-a", ScanType = "Pickup", Location = "Depot" },
        new() { Id = "scan::2", CourierId = "courier-b", ScanType = "Delivered", Location = "Door", Notes = "Signed: A. Recipient" }
    ];

    [Fact]
    public void VisibleTo_Courier_SeesOnlyOwnScans()
    {
        // Act
        var visible = ScanVisibility.VisibleTo(Courier("courier-a"), Scans);

        // Assert
        var scan = Assert.Single(visible);
        Assert.Equal("scan::1", scan.Id);
    }

    [Theory]
    [InlineData(ApiRoles.Admin)]
    [InlineData(ApiRoles.Manager)]
    public void VisibleTo_AdminOrManager_SeesEveryScan(string role)
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Test"));

        // Act / Assert
        Assert.Equal(2, ScanVisibility.VisibleTo(user, Scans).Count);
    }

    [Fact]
    public void VisibleTo_CourierWithoutCourierIdClaim_SeesNothing()
    {
        // Arrange
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, ApiRoles.Courier)], "Test"));

        // Act / Assert
        Assert.Empty(ScanVisibility.VisibleTo(user, Scans));
    }

    [Fact]
    public async Task GetScanHistory_AsOtherCourier_DoesNotReturnTheirScans()
    {
        // Arrange
        var service = new Mock<IShipmentService>(MockBehavior.Strict);
        service.Setup(x => x.GetScansAsync("APX-10000001", It.IsAny<CancellationToken>())).ReturnsAsync(Scans.ToList());
        var controller = new ShipmentsV2Controller(service.Object)
        {
            ControllerContext = new ControllerContext(new ActionContext(
                new DefaultHttpContext { User = Courier("courier-a") },
                new RouteData(new RouteValueDictionary { ["version"] = "2" }), new ControllerActionDescriptor()))
        };

        // Act
        var result = await controller.GetScanHistory("APX-10000001", CancellationToken.None);

        // Assert
        var body = Assert.IsType<ScanHistoryResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.All(body.Scans, scan => Assert.Equal("courier-a", scan.CourierId));
    }

    private static ClaimsPrincipal Courier(string courierId) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.Role, ApiRoles.Courier), new Claim(ApiClaims.CourierId, courierId)], "Test"));
}
