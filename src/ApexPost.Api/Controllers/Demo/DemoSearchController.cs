// =====================================================================================================
// DEMO (Week 6 A2) - FIXED VERSION. Lives only on branch week6-vuln-demo. NEVER MERGE.
// The previous commit on this branch is the deliberately vulnerable version the scanners were run on.
// Only answers in Development; returns 404 everywhere else.
// =====================================================================================================
using System.Text.Encodings.Web;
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
    /// <summary>FIXED: FromSql turns each interpolated value into a SqlParameter (@p0); input is never part of the SQL text.</summary>
    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string city, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        var rows = await dbContext.ShipmentMetadata
            .FromSql($"SELECT * FROM dbo.ShipmentApiMetadata WHERE RecipientCity = {city}")
            .AsNoTracking()
            .Select(x => new { x.TrackingNumber, x.RecipientCity, x.Status })
            .ToListAsync(cancellationToken);
        return Ok(rows);
    }

    /// <summary>FIXED: the value is HTML-encoded before it is written into the page.</summary>
    [HttpGet("greeting")]
    public async Task Greeting([FromQuery] string name)
    {
        if (!environment.IsDevelopment())
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        Response.ContentType = "text/html; charset=utf-8";
        await Response.WriteAsync("<html><body><h1>Hello " + HtmlEncoder.Default.Encode(name ?? string.Empty) + "</h1></body></html>");
    }
}
