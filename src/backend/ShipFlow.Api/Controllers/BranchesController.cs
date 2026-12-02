using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Organization;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/branches")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class BranchesController : ControllerBase
{
    private readonly IBranchService _branchService;

    public BranchesController(IBranchService branchService)
    {
        _branchService = branchService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BranchDto>>> GetBranches(CancellationToken cancellationToken)
    {
        return Ok(await _branchService.GetBranchesAsync(cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BranchDto>> GetBranchById(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _branchService.GetBranchByIdAsync(id, cancellationToken));
    }

    [HasPermission(SystemPermissions.BranchManage)]
    [HttpPost]
    public async Task<ActionResult<BranchDto>> CreateBranch(
        [FromBody] CreateBranchRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _branchService.CreateBranchAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.BranchManage)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BranchDto>> UpdateBranch(
        Guid id,
        [FromBody] UpdateBranchRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _branchService.UpdateBranchAsync(id, request, cancellationToken));
    }

    [HttpGet("{id:guid}/warehouses")]
    public async Task<ActionResult<IReadOnlyList<WarehouseDto>>> GetWarehouses(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _branchService.GetWarehousesAsync(id, cancellationToken));
    }

    [HasPermission(SystemPermissions.BranchManage)]
    [HttpPost("{id:guid}/warehouses")]
    public async Task<ActionResult<WarehouseDto>> CreateWarehouse(
        Guid id,
        [FromBody] CreateWarehouseRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _branchService.CreateWarehouseAsync(id, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
