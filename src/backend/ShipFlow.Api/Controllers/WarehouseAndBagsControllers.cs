using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Dispatch;
using ShipFlow.Application.Warehouse;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/warehouse")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class WarehouseController : ControllerBase
{
    private readonly IWarehouseService _warehouseService;
    private readonly IManifestService _manifestService;

    public WarehouseController(IWarehouseService warehouseService, IManifestService manifestService)
    {
        _warehouseService = warehouseService;
        _manifestService = manifestService;
    }

    [HasPermission(SystemPermissions.WarehouseReceive)]
    [HttpPost("receive-origin")]
    public async Task<ActionResult<WarehouseScanResultDto>> ReceiveOrigin(
        [FromBody] ReceiveOriginRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        return Ok(await _warehouseService.ReceiveOriginAsync(request, idempotencyKey, cancellationToken));
    }

    [HasPermission(SystemPermissions.WarehouseSort)]
    [HttpPost("sort")]
    public async Task<ActionResult<WarehouseScanResultDto>> Sort(
        [FromBody] SortShipmentRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _warehouseService.SortShipmentAsync(request, cancellationToken));
    }

    [HasPermission(SystemPermissions.WarehouseReceive)]
    [HttpPost("receive-destination")]
    public async Task<ActionResult<WarehouseScanResultDto>> ReceiveDestination(
        [FromBody] ReceiveDestinationRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _manifestService.ReceiveDestinationAsync(request, cancellationToken));
    }

    [HasPermission(SystemPermissions.WarehouseReceive)]
    [HttpGet("discrepancies")]
    public async Task<ActionResult<PagedResult<WarehouseDiscrepancyDto>>> GetDiscrepancies(
        [FromQuery] Guid? branchId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _warehouseService.GetDiscrepanciesAsync(branchId, page, pageSize, cancellationToken));
    }
}

[ApiController]
[Route("api/v1/bags")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class BagsController : ControllerBase
{
    private readonly IBaggingService _baggingService;

    public BagsController(IBaggingService baggingService)
    {
        _baggingService = baggingService;
    }

    [HasPermission(SystemPermissions.BagManage)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<BagDto>>> GetBags(
        [FromQuery] string? status,
        [FromQuery] Guid? branchId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _baggingService.GetBagsAsync(status, branchId, page, pageSize, cancellationToken));
    }

    [HasPermission(SystemPermissions.BagManage)]
    [HttpPost]
    public async Task<ActionResult<BagDto>> CreateBag(
        [FromBody] CreateBagRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _baggingService.CreateBagAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.BagManage)]
    [HttpPost("{id:guid}/shipments")]
    public async Task<ActionResult<BagDto>> AddShipment(
        Guid id,
        [FromBody] AddShipmentToBagRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _baggingService.AddShipmentToBagAsync(id, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.BagManage)]
    [HttpDelete("{id:guid}/shipments/{shipmentId:guid}")]
    public async Task<ActionResult<BagDto>> RemoveShipment(
        Guid id,
        Guid shipmentId,
        CancellationToken cancellationToken)
    {
        return Ok(await _baggingService.RemoveShipmentFromBagAsync(id, shipmentId, cancellationToken));
    }

    [HasPermission(SystemPermissions.BagManage)]
    [HttpPost("{id:guid}/seal")]
    public async Task<ActionResult<BagDto>> SealBag(
        Guid id,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        return Ok(await _baggingService.SealBagAsync(id, idempotencyKey, cancellationToken));
    }

    [HasPermission(SystemPermissions.BagManage)]
    [HttpPost("{id:guid}/reopen")]
    public async Task<ActionResult<BagDto>> ReopenBag(
        Guid id,
        [FromBody] ReopenBagRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _baggingService.ReopenBagAsync(id, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.BagManage)]
    [HttpGet("{id:guid}/manifest")]
    public async Task<ActionResult<BagManifestDto>> GetManifest(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _baggingService.GetBagManifestAsync(id, cancellationToken));
    }
}
