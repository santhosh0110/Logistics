using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Platform;
using ShipFlow.Application.ReportingAndSync;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/reports")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HasPermission(SystemPermissions.ReportView)]
    [HttpGet("dashboard-kpis")]
    public async Task<ActionResult<DashboardKpisDto>> GetDashboardKpis(CancellationToken cancellationToken)
    {
        return Ok(await _reportService.GetDashboardKpisAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.ReportView)]
    [HttpGet("shipments-summary")]
    public async Task<ActionResult<IReadOnlyList<ShipmentStatusCountDto>>> GetShipmentsSummary(CancellationToken cancellationToken)
    {
        return Ok(await _reportService.GetShipmentsSummaryAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.ReportView)]
    [HttpGet("cod-summary")]
    public async Task<ActionResult<CodSummaryDto>> GetCodSummary(CancellationToken cancellationToken)
    {
        return Ok(await _reportService.GetCodSummaryAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.ReportView)]
    [HttpGet("branch-performance")]
    public async Task<ActionResult<IReadOnlyList<BranchPerformanceDto>>> GetBranchPerformance(CancellationToken cancellationToken)
    {
        return Ok(await _reportService.GetBranchPerformanceAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.AuditView)]
    [HttpGet("audit-logs")]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAuditLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _reportService.GetAuditLogsAsync(page, pageSize, cancellationToken));
    }
}

[ApiController]
[Route("api/v1")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class NotificationsAndSupportController : ControllerBase
{
    private readonly INotificationAndSupportService _service;

    public NotificationsAndSupportController(INotificationAndSupportService service)
    {
        _service = service;
    }

    [HttpGet("notifications")]
    public async Task<ActionResult<PagedResult<NotificationDto>>> GetNotifications(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _service.GetNotificationsAsync(page, pageSize, cancellationToken));
    }

    [HttpPost("notifications/{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        await _service.MarkNotificationReadAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("support/tickets")]
    public async Task<ActionResult<PagedResult<SupportTicketDto>>> GetTickets(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _service.GetMyCompanyTicketsAsync(page, pageSize, cancellationToken));
    }

    [HttpPost("support/tickets")]
    public async Task<ActionResult<SupportTicketDto>> CreateTicket(
        [FromBody] CreateSupportTicketRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _service.CreateSupportTicketAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}

[ApiController]
[Route("api/v1/mobile")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class MobileController : ControllerBase
{
    private readonly IMobileSyncService _mobileSyncService;

    public MobileController(IMobileSyncService mobileSyncService)
    {
        _mobileSyncService = mobileSyncService;
    }

    [HttpGet("bootstrap")]
    public async Task<ActionResult<MobileBootstrapDto>> GetBootstrap(CancellationToken cancellationToken)
    {
        return Ok(await _mobileSyncService.GetBootstrapAsync(cancellationToken));
    }

    [HttpPost("sync")]
    public async Task<ActionResult<MobileSyncBatchResponse>> Sync(
        [FromBody] MobileSyncBatchRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _mobileSyncService.ProcessSyncBatchAsync(request, cancellationToken));
    }
}
