using Microsoft.AspNetCore.Mvc;
using TheStacks.Layered.Infrastructure.Persistence;

namespace TheStacks.Layered.Web.Controllers;

/// <summary>
/// Metadata routes used when the backend is opened directly rather than
/// through the hub. Property names are intentionally lowercase here, matching
/// docs/CONTRACT.md; the library DTOs remain PascalCase.
/// </summary>
[ApiController]
public sealed class MetaController : ControllerBase
{
    [HttpGet("/")]
    public IActionResult GetRoot() => Ok(new
    {
        pattern = "layered",
        hub = "http://localhost:5080/?pattern=layered"
    });

    [HttpGet("/api/meta")]
    public IActionResult GetMeta() => Ok(new
    {
        slug = "layered",
        name = "Layered",
        family = "N-tier",
        port = 5084,
        tagline = "Controllers, services, repositories.",
        database = DatabaseBootstrapper.DatabaseName,
        source = "patterns/layered"
    });

    [HttpGet("/api/health")]
    public IActionResult GetHealth() => Ok(new
    {
        status = "ok",
        database = DatabaseBootstrapper.DatabaseName,
        pattern = "layered"
    });
}
