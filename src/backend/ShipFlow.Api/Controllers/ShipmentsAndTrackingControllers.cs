using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Shipments;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/shipments")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class ShipmentsController : ControllerBase
{
    private readonly IShipmentService _shipmentService;

    public ShipmentsController(IShipmentService shipmentService)
    {
        _shipmentService = shipmentService;
    }

    [HasPermission(SystemPermissions.ShipmentView)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<ShipmentSummaryDto>>> GetShipments(
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _shipmentService.GetShipmentsAsync(status, search, page, pageSize, cancellationToken));
    }

    [HasPermission(SystemPermissions.ShipmentView)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ShipmentDto>> GetShipmentById(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _shipmentService.GetShipmentByIdAsync(id, cancellationToken));
    }

    [HasPermission(SystemPermissions.ShipmentBook)]
    [HttpPost]
    public async Task<ActionResult<ShipmentDto>> BookShipment(
        [FromBody] BookShipmentRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var booked = await _shipmentService.BookShipmentAsync(request, idempotencyKey, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, booked);
    }

    [HasPermission(SystemPermissions.ShipmentView)]
    [HttpGet("{id:guid}/label")]
    public async Task<ActionResult<ShipmentLabelDto>> GetLabel(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _shipmentService.GetShipmentLabelAsync(id, cancellationToken));
    }

    [HasPermission(SystemPermissions.ShipmentCancel)]
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<ShipmentDto>> Cancel(
        Guid id,
        [FromBody] ShipmentReasonRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _shipmentService.CancelShipmentAsync(id, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.ShipmentHold)]
    [HttpPost("{id:guid}/hold")]
    public async Task<ActionResult<ShipmentDto>> Hold(
        Guid id,
        [FromBody] ShipmentReasonRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _shipmentService.HoldShipmentAsync(id, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.ShipmentHold)]
    [HttpPost("{id:guid}/release-hold")]
    public async Task<ActionResult<ShipmentDto>> ReleaseHold(
        Guid id,
        [FromBody] ShipmentReasonRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _shipmentService.ReleaseHoldAsync(id, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.ShipmentHold)]
    [HttpPost("{id:guid}/customs-clearance")]
    public async Task<ActionResult<ShipmentDto>> StartCustomsClearance(
        Guid id,
        [FromBody] ShipmentReasonRequest request,
        CancellationToken cancellationToken)
        => Ok(await _shipmentService.StartCustomsClearanceAsync(id, request, cancellationToken));

    [HasPermission(SystemPermissions.ShipmentHold)]
    [HttpPost("{id:guid}/customs-hold")]
    public async Task<ActionResult<ShipmentDto>> HoldAtCustoms(
        Guid id,
        [FromBody] ShipmentReasonRequest request,
        CancellationToken cancellationToken)
        => Ok(await _shipmentService.HoldAtCustomsAsync(id, request, cancellationToken));

    [HasPermission(SystemPermissions.ShipmentHold)]
    [HttpPost("{id:guid}/customs-release")]
    public async Task<ActionResult<ShipmentDto>> ReleaseFromCustoms(
        Guid id,
        [FromBody] ShipmentReasonRequest request,
        CancellationToken cancellationToken)
        => Ok(await _shipmentService.ReleaseFromCustomsAsync(id, request, cancellationToken));

    [HasPermission(SystemPermissions.ShipmentView)]
    [HttpGet("{id:guid}/commercial-invoice")]
    public async Task<ActionResult<CommercialInvoiceDto>> GetCommercialInvoice(Guid id, CancellationToken cancellationToken)
        => Ok(await _shipmentService.GetCommercialInvoiceAsync(id, cancellationToken));

    [HasPermission(SystemPermissions.ShipmentView)]
    [HttpGet("{id:guid}/thermal-label")]
    public async Task<ActionResult<ThermalLabelDto>> GetThermalLabel(Guid id, CancellationToken cancellationToken)
        => Ok(await _shipmentService.GetThermalLabelAsync(id, cancellationToken));
}

[ApiController]
[Route("api/v1/tracking")]
public sealed class TrackingController : ControllerBase
{
    private readonly IShipmentService _shipmentService;

    public TrackingController(IShipmentService shipmentService)
    {
        _shipmentService = shipmentService;
    }

    [AllowAnonymous]
    [HttpGet("public/{awb}")]
    public async Task<ActionResult<PublicTrackingDto>> GetPublicTracking(
        string awb,
        CancellationToken cancellationToken)
    {
        return Ok(await _shipmentService.GetPublicTrackingAsync(awb, cancellationToken));
    }

    [Authorize(Policy = "TenantAuthenticated")]
    [HasPermission(SystemPermissions.ShipmentView)]
    [HttpGet("shipments/{id:guid}")]
    public async Task<ActionResult<IReadOnlyList<ShipmentTrackingDto>>> GetAuthenticatedTimeline(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _shipmentService.GetAuthenticatedTimelineAsync(id, cancellationToken));
    }
}
