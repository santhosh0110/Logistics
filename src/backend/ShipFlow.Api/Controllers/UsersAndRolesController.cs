using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Organization;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class UsersController : ControllerBase
{
    private readonly IUserManagementService _userService;

    public UsersController(IUserManagementService userService)
    {
        _userService = userService;
    }

    [HasPermission(SystemPermissions.UserManage)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> GetUsers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _userService.GetUsersAsync(page, pageSize, cancellationToken));
    }

    [HasPermission(SystemPermissions.UserManage)]
    [HttpPost]
    public async Task<ActionResult<UserDto>> CreateUser(
        [FromBody] CreateUserRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _userService.CreateUserAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.UserManage)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UserDto>> UpdateUser(
        Guid id,
        [FromBody] UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _userService.UpdateUserAsync(id, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.UserManage)]
    [HttpPut("{id:guid}/branches")]
    public async Task<ActionResult<UserDto>> UpdateUserBranches(
        Guid id,
        [FromBody] UpdateUserBranchesRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _userService.UpdateUserBranchesAsync(id, request, cancellationToken));
    }

    [HasPermission(SystemPermissions.UserManage)]
    [HttpPut("{id:guid}/roles")]
    public async Task<ActionResult<UserDto>> UpdateUserRoles(
        Guid id,
        [FromBody] UpdateUserRolesRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _userService.UpdateUserRolesAsync(id, request, cancellationToken));
    }
}

[ApiController]
[Route("api/v1")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class RolesController : ControllerBase
{
    private readonly IRoleManagementService _roleService;

    public RolesController(IRoleManagementService roleService)
    {
        _roleService = roleService;
    }

    [HasPermission(SystemPermissions.RoleManage)]
    [HttpGet("permissions")]
    public async Task<ActionResult<IReadOnlyList<PermissionDto>>> GetPermissions(CancellationToken cancellationToken)
    {
        return Ok(await _roleService.GetPermissionsAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.RoleManage)]
    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<RoleDto>>> GetRoles(CancellationToken cancellationToken)
    {
        return Ok(await _roleService.GetRolesAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.RoleManage)]
    [HttpPost("roles")]
    public async Task<ActionResult<RoleDto>> CreateRole(
        [FromBody] CreateRoleRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _roleService.CreateRoleAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.RoleManage)]
    [HttpPut("roles/{id:guid}")]
    public async Task<ActionResult<RoleDto>> UpdateRole(
        Guid id,
        [FromBody] UpdateRoleRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _roleService.UpdateRoleAsync(id, request, cancellationToken));
    }
}
