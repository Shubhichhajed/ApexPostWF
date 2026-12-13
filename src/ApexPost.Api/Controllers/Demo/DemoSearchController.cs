// =====================================================================================================
// DEMO - DELIBERATELY VULNERABLE CODE (Week 6 A2). Lives only on branch week6-vuln-demo. NEVER MERGE.
// Purpose: give the SAST tools a real SQL injection and a real reflected XSS to find, then fix them.
// Only answers in Development; returns 404 everywhere else.
// =====================================================================================================
using Asp.Versioning;
using ApexPost.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Api.Controllers.Demo;

[ApiController]
[ApiVersionNeutral]
[AllowAnonymous]
[Route("demo")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class DemoSearchController(ApexPostApiDbContext dbContext, IHostEnvironment environment) : ControllerBase
{
    /// <summary>VULNERABLE: user input concatenated into SQL (SQL injection).</summary>
    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string city, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        var rows = await dbContext.ShipmentMetadata
            .FromSqlRaw($"SELECT * FROM dbo.ShipmentApiMetadata WHERE RecipientCity = '{city}'")
            .AsNoTracking()
            .Select(x => new { x.TrackingNumber, x.RecipientCity, x.Status })
            .ToListAsync(cancellationToken);
        return Ok(rows);
    }

    /// <summary>VULNERABLE: user input written into an HTML response without encoding (reflected XSS).</summary>
    [HttpGet("greeting")]
    public async Task Greeting([FromQuery] string name)
    {
        if (!environment.IsDevelopment())
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        Response.ContentType = "text/html; charset=utf-8";
        await Response.WriteAsync("<html><body><h1>Hello " + name + "</h1></body></html>");
    }
}
