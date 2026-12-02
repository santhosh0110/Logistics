using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Platform;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/platform")]
[Authorize(Policy = "SuperAdminOnly")]
public sealed class PlatformController : ControllerBase
{
    private readonly IPlatformService _platformService;
    private readonly HealthCheckService _healthCheckService;

    public PlatformController(IPlatformService platformService, HealthCheckService healthCheckService)
    {
        _platformService = platformService;
        _healthCheckService = healthCheckService;
    }

    [HttpGet("plans")]
    public async Task<ActionResult<IReadOnlyList<SubscriptionPlanDto>>> GetPlans(CancellationToken cancellationToken)
    {
        return Ok(await _platformService.GetPlansAsync(cancellationToken));
    }

    [HttpPost("plans")]
    public async Task<ActionResult<SubscriptionPlanDto>> CreatePlan(
        [FromBody] CreatePlanRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _platformService.CreatePlanAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("companies")]
    public async Task<ActionResult<PagedResult<CompanySummaryDto>>> GetCompanies(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _platformService.GetCompaniesAsync(status, page, pageSize, cancellationToken));
    }

    [HttpPost("companies/{id:guid}/approve")]
    public async Task<IActionResult> ApproveCompany(Guid id, CancellationToken cancellationToken)
    {
        await _platformService.ApproveCompanyAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("companies/{id:guid}/reject")]
    public async Task<IActionResult> RejectCompany(
        Guid id,
        [FromBody] CompanyDecisionRequest request,
        CancellationToken cancellationToken)
    {
        await _platformService.RejectCompanyAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("companies/{id:guid}/suspend")]
    public async Task<IActionResult> SuspendCompany(
        Guid id,
        [FromBody] CompanyDecisionRequest request,
        CancellationToken cancellationToken)
    {
        await _platformService.SuspendCompanyAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("companies/{id:guid}/reactivate")]
    public async Task<IActionResult> ReactivateCompany(Guid id, CancellationToken cancellationToken)
    {
        await _platformService.ReactivateCompanyAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("analytics")]
    public async Task<ActionResult<PlatformAnalyticsDto>> GetAnalytics(CancellationToken cancellationToken)
    {
        return Ok(await _platformService.GetAnalyticsAsync(cancellationToken));
    }

    [HttpGet("health-summary")]
    public async Task<ActionResult<object>> GetHealthSummary(CancellationToken cancellationToken)
    {
        var report = await _healthCheckService.CheckHealthAsync(cancellationToken);
        return Ok(new
        {
            status = report.Status.ToString(),
            totalDurationMs = report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.ToDictionary(
                e => e.Key,
                e => new { status = e.Value.Status.ToString(), durationMs = e.Value.Duration.TotalMilliseconds })
        });
    }

    [HttpGet("support-tickets")]
    public async Task<ActionResult<PagedResult<SupportTicketDto>>> GetSupportTickets(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _platformService.GetSupportTicketsAsync(status, page, pageSize, cancellationToken));
    }

    [HttpPatch("support-tickets/{id:guid}")]
    public async Task<ActionResult<SupportTicketDto>> UpdateSupportTicket(
        Guid id,
        [FromBody] UpdateSupportTicketRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _platformService.UpdateSupportTicketAsync(id, request, cancellationToken));
    }
}
