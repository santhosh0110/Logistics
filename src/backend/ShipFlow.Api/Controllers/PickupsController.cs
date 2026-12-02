using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Pickup;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/pickups")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class PickupsController : ControllerBase
{
    private readonly IPickupService _pickupService;

    public PickupsController(IPickupService pickupService)
    {
        _pickupService = pickupService;
    }

    [HasPermission(SystemPermissions.ShipmentView)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<PickupDto>>> GetPickups(
        [FromQuery] string? status,
        [FromQuery] Guid? branchId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _pickupService.GetPickupsAsync(status, branchId, page, pageSize, cancellationToken));
    }

    [HasPermission(SystemPermissions.PickupConfirm)]
    [HttpGet("my-assignments")]
    public async Task<ActionResult<IReadOnlyList<PickupDto>>> GetMyAssignments(CancellationToken cancellationToken)
    {
        return Ok(await _pickupService.GetMyAssignmentsAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.PickupAssign)]
    [HttpPost("{id:guid}/assign")]
    public async Task<ActionResult<PickupDto>> Assign(
        Guid id,
        [FromBody] AssignPickupRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _pickupService.AssignPickupAsync(id, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.PickupConfirm)]
    [HttpPost("{id:guid}/confirm")]
    public async Task<ActionResult<PickupDto>> Confirm(
        Guid id,
        [FromBody] ConfirmPickupRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        return Ok(await _pickupService.ConfirmPickupAsync(id, request, idempotencyKey, cancellationToken));
    }

    [HasPermission(SystemPermissions.PickupConfirm)]
    [HttpPost("{id:guid}/fail")]
    public async Task<ActionResult<PickupDto>> Fail(
        Guid id,
        [FromBody] FailPickupRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _pickupService.FailPickupAsync(id, request, cancellationToken));
    }
}
