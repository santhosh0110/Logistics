using Microsoft.AspNetCore.Mvc;
using ShipFlow.Application.Common.Interfaces;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/system")]
public sealed class SystemController : ControllerBase
{
    private readonly IDateTimeProvider _dateTimeProvider;

    public SystemController(IDateTimeProvider dateTimeProvider)
    {
        _dateTimeProvider = dateTimeProvider;
    }

    [HttpGet("ping")]
    public IActionResult Ping()
    {
        return Ok(new
        {
            service = "ShipFlow.Api",
            version = "v1",
            utcNow = _dateTimeProvider.UtcNow
        });
    }
}
