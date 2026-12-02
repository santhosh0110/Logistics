using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Delivery;
using ShipFlow.Application.Dispatch;
using ShipFlow.Application.Shipments;
using ShipFlow.Domain.Constants;
using ShipFlow.Domain.Exceptions;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/transit")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class TransitController : ControllerBase
{
    private readonly ITransitService _transitService;

    public TransitController(ITransitService transitService)
    {
        _transitService = transitService;
    }

    [HasPermission(SystemPermissions.ShipmentView)]
    [HttpGet("manifests/{id:guid}/events")]
    public async Task<ActionResult<IReadOnlyList<TransitEventDto>>> GetEvents(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _transitService.GetEventsAsync(id, cancellationToken));
    }

    [HasPermission(SystemPermissions.TransitManage)]
    [HttpPost("manifests/{id:guid}/events")]
    public async Task<ActionResult<TransitEventDto>> RecordEvent(
        Guid id,
        [FromBody] RecordTransitEventRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _transitService.RecordEventAsync(id, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.TransitManage)]
    [HttpGet("my-trips")]
    public async Task<ActionResult<IReadOnlyList<ManifestDto>>> GetMyTrips(CancellationToken cancellationToken)
    {
        return Ok(await _transitService.GetMyTripsAsync(cancellationToken));
    }
}

[ApiController]
[Route("api/v1/deliveries")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class DeliveriesController : ControllerBase
{
    private readonly IDeliveryService _deliveryService;

    public DeliveriesController(IDeliveryService deliveryService)
    {
        _deliveryService = deliveryService;
    }

    [HasPermission(SystemPermissions.ShipmentView)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<DeliveryAssignmentDto>>> GetDeliveries(
        [FromQuery] Guid? branchId,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _deliveryService.GetDeliveriesAsync(branchId, status, page, pageSize, cancellationToken));
    }

    [HasPermission(SystemPermissions.DeliveryComplete)]
    [HttpGet("my-assignments")]
    public async Task<ActionResult<IReadOnlyList<DeliveryAssignmentDto>>> GetMyAssignments(CancellationToken cancellationToken)
    {
        return Ok(await _deliveryService.GetMyAssignmentsAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.DeliveryAssign)]
    [HttpPost("assign")]
    public async Task<ActionResult<DeliveryAssignmentDto>> Assign(
        [FromBody] AssignDeliveryRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _deliveryService.AssignDeliveryAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.DeliveryComplete)]
    [HttpPost("{shipmentId:guid}/fail")]
    public async Task<ActionResult<DeliveryAssignmentDto>> Fail(
        Guid shipmentId,
        [FromBody] FailDeliveryRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _deliveryService.FailDeliveryAsync(shipmentId, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.DeliveryAssign)]
    [HttpPost("{shipmentId:guid}/reattempt")]
    public async Task<ActionResult<DeliveryAssignmentDto>> Reattempt(
        Guid shipmentId,
        [FromBody] ReattemptDeliveryRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _deliveryService.ReattemptDeliveryAsync(shipmentId, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.DeliveryRto)]
    [HttpPost("{shipmentId:guid}/rto")]
    public async Task<ActionResult<ShipmentDto>> InitiateRto(
        Guid shipmentId,
        [FromBody] InitiateRtoRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _deliveryService.InitiateRtoAsync(shipmentId, request, cancellationToken));
    }
}

[ApiController]
[Route("api/v1/proof-of-delivery")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class ProofOfDeliveryController : ControllerBase
{
    private const long MaxMediaBytes = 5 * 1024 * 1024;
    private readonly IDeliveryService _deliveryService;
    private readonly IFileStorage _fileStorage;

    public ProofOfDeliveryController(IDeliveryService deliveryService, IFileStorage fileStorage)
    {
        _deliveryService = deliveryService;
        _fileStorage = fileStorage;
    }

    [HasPermission(SystemPermissions.DeliveryComplete)]
    [HttpPost("{shipmentId:guid}/media")]
    [RequestSizeLimit(MaxMediaBytes)]
    public async Task<ActionResult<PodMediaUploadResultDto>> UploadMedia(
        Guid shipmentId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0 || file.Length > MaxMediaBytes)
        {
            throw new ValidationDomainException("POD media file must be between 1 byte and 5 MB.");
        }

        await using var stream = file.OpenReadStream();
        var path = await _fileStorage.SaveAsync($"pod/{shipmentId:N}", file.FileName, stream, file.ContentType, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new PodMediaUploadResultDto(path, file.ContentType, file.Length));
    }

    [HasPermission(SystemPermissions.DeliveryComplete)]
    [HttpPost("{shipmentId:guid}/complete")]
    public async Task<ActionResult<ProofOfDeliveryDto>> Complete(
        Guid shipmentId,
        [FromBody] CompletePodRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        return Ok(await _deliveryService.CompleteDeliveryAsync(shipmentId, request, idempotencyKey, cancellationToken));
    }
}
