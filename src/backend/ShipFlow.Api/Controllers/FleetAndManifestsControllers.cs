using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Dispatch;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/vehicles")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class VehiclesController : ControllerBase
{
    private readonly IFleetService _fleetService;

    public VehiclesController(IFleetService fleetService)
    {
        _fleetService = fleetService;
    }

    [HasPermission(SystemPermissions.ManifestManage)]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<VehicleDto>>> GetVehicles(CancellationToken cancellationToken)
    {
        return Ok(await _fleetService.GetVehiclesAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.ManifestManage)]
    [HttpPost]
    public async Task<ActionResult<VehicleDto>> CreateVehicle(
        [FromBody] CreateVehicleRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _fleetService.CreateVehicleAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.ManifestManage)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<VehicleDto>> UpdateVehicle(
        Guid id,
        [FromBody] UpdateVehicleRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _fleetService.UpdateVehicleAsync(id, request, cancellationToken));
    }
}

[ApiController]
[Route("api/v1/drivers")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class DriversController : ControllerBase
{
    private readonly IFleetService _fleetService;

    public DriversController(IFleetService fleetService)
    {
        _fleetService = fleetService;
    }

    [HasPermission(SystemPermissions.ManifestManage)]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DriverDto>>> GetDrivers(CancellationToken cancellationToken)
    {
        return Ok(await _fleetService.GetDriversAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.ManifestManage)]
    [HttpPost]
    public async Task<ActionResult<DriverDto>> CreateDriver(
        [FromBody] CreateDriverRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _fleetService.CreateDriverAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.ManifestManage)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<DriverDto>> UpdateDriver(
        Guid id,
        [FromBody] UpdateDriverRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _fleetService.UpdateDriverAsync(id, request, cancellationToken));
    }
}

[ApiController]
[Route("api/v1/manifests")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class ManifestsController : ControllerBase
{
    private readonly IManifestService _manifestService;

    public ManifestsController(IManifestService manifestService)
    {
        _manifestService = manifestService;
    }

    [HasPermission(SystemPermissions.ManifestManage)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<ManifestDto>>> GetManifests(
        [FromQuery] string? status,
        [FromQuery] Guid? branchId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _manifestService.GetManifestsAsync(status, branchId, page, pageSize, cancellationToken));
    }

    [HasPermission(SystemPermissions.ManifestManage)]
    [HttpPost]
    public async Task<ActionResult<ManifestDto>> CreateManifest(
        [FromBody] CreateManifestRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _manifestService.CreateManifestAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.ManifestManage)]
    [HttpPost("{id:guid}/items")]
    public async Task<ActionResult<ManifestDto>> AddItem(
        Guid id,
        [FromBody] AddManifestItemRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _manifestService.AddItemAsync(id, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.ManifestManage)]
    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<ManifestDto>> Close(
        Guid id,
        [FromBody] CloseManifestRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        return Ok(await _manifestService.CloseManifestAsync(id, request, idempotencyKey, cancellationToken));
    }

    [HasPermission(SystemPermissions.ManifestDispatch)]
    [HttpPost("{id:guid}/dispatch")]
    public async Task<ActionResult<ManifestDto>> Dispatch(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _manifestService.DispatchManifestAsync(id, cancellationToken));
    }

    [HasPermission(SystemPermissions.WarehouseReceive)]
    [HttpPost("{id:guid}/receive")]
    public async Task<ActionResult<ReceiveManifestResultDto>> Receive(
        Guid id,
        [FromBody] ReceiveManifestRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _manifestService.ReceiveManifestAsync(id, request, cancellationToken));
    }
}
