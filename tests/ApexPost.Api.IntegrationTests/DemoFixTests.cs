using System.Net;
using ApexPost.Api.IntegrationTests.Infrastructure;
using Xunit;

namespace ApexPost.Api.IntegrationTests;

/// <summary>week6-vuln-demo only: the demo endpoints are not reachable outside Development (the test host runs as "Testing").</summary>
public sealed class DemoFixTests(ApiTestHost host) : IClassFixture<ApiTestHost>
{
    [Theory]
    [InlineData("demo/search?city=x'%20OR%20'1'='1")]
    [InlineData("demo/greeting?name=%3Cscript%3Ealert(1)%3C/script%3E")]
    public async Task DemoEndpoints_OutsideDevelopment_Return404(string url)
    {
        using var client = host.CreateClientAs(null);

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
