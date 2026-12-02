using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ShipFlow.Application.ReportingAndSync;

namespace ShipFlow.Api.Hubs;

[Authorize]
public sealed class LogisticsHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var portalScope = Context.User?.FindFirst("portal_scope")?.Value;
        var companyClaim = Context.User?.FindFirst("company_id")?.Value;

        if (string.Equals(portalScope, "SuperAdmin", StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParse(companyClaim, out var companyId))
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"tenant:{companyId:D}");

        foreach (var branchClaim in Context.User!.FindAll("branch_id"))
        {
            if (Guid.TryParse(branchClaim.Value, out var branchId))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, $"branch:{companyId:D}:{branchId:D}");
            }
        }

        await base.OnConnectedAsync();
    }
}

public sealed class SignalRRealtimeNotifier : IRealtimeNotifier
{
    private readonly IHubContext<LogisticsHub> _hubContext;

    public SignalRRealtimeNotifier(IHubContext<LogisticsHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public async Task PublishShipmentStatusUpdatedAsync(
        Guid companyId,
        Guid? branchId,
        Guid shipmentId,
        string awbNumber,
        string newStatus,
        CancellationToken cancellationToken = default)
    {
        var payload = new { shipmentId, awbNumber, newStatus, utc = DateTime.UtcNow };
        await _hubContext.Clients.Group($"tenant:{companyId:D}")
            .SendAsync("ShipmentStatusUpdated", payload, cancellationToken);
    }

    public async Task PublishBranchReceivingAlertAsync(
        Guid companyId,
        Guid branchId,
        string message,
        CancellationToken cancellationToken = default)
    {
        var payload = new { branchId, message, utc = DateTime.UtcNow };
        await _hubContext.Clients.Group($"branch:{companyId:D}:{branchId:D}")
            .SendAsync("BranchReceivingAlert", payload, cancellationToken);
    }

    public async Task PublishDashboardKpiChangedAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        await _hubContext.Clients.Group($"tenant:{companyId:D}")
            .SendAsync("DashboardKpiChanged", new { utc = DateTime.UtcNow }, cancellationToken);
    }
}
