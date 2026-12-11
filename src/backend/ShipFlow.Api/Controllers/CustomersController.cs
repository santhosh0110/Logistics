using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Customers;
using ShipFlow.Application.Global;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/customers")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class CustomersController : ControllerBase
{
    private readonly ICustomerService _customerService;
    private readonly IGdprService _gdprService;

    public CustomersController(ICustomerService customerService, IGdprService gdprService)
    {
        _customerService = customerService;
        _gdprService = gdprService;
    }

    [HasPermission(SystemPermissions.CustomerManage)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<CustomerDto>>> GetCustomers(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _customerService.GetCustomersAsync(search, page, pageSize, cancellationToken));
    }

    [HasPermission(SystemPermissions.CustomerManage)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CustomerDto>> GetCustomerById(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _customerService.GetCustomerByIdAsync(id, cancellationToken));
    }

    [HasPermission(SystemPermissions.CustomerManage)]
    [HttpPost]
    public async Task<ActionResult<CustomerDto>> CreateCustomer(
        [FromBody] CreateCustomerRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _customerService.CreateCustomerAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.CustomerManage)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CustomerDto>> UpdateCustomer(
        Guid id,
        [FromBody] UpdateCustomerRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _customerService.UpdateCustomerAsync(id, request, cancellationToken));
    }

    [HttpGet("me/addresses")]
    public async Task<ActionResult<IReadOnlyList<CustomerAddressDto>>> GetMyAddresses(CancellationToken cancellationToken)
    {
        return Ok(await _customerService.GetMyAddressesAsync(cancellationToken));
    }

    [HttpPost("me/addresses")]
    public async Task<ActionResult<CustomerAddressDto>> CreateMyAddress(
        [FromBody] CreateCustomerAddressRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _customerService.CreateMyAddressAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpDelete("me/addresses/{addressId:guid}")]
    public async Task<IActionResult> DeleteMyAddress(Guid addressId, CancellationToken cancellationToken)
    {
        await _customerService.DeleteMyAddressAsync(addressId, cancellationToken);
        return NoContent();
    }

    [HttpGet("me/export-data")]
    public async Task<ActionResult<CustomerGdprExportDto>> ExportMyData(CancellationToken cancellationToken)
        => Ok(await _gdprService.ExportMyDataAsync(cancellationToken));

    [HttpPost("me/anonymize")]
    public async Task<ActionResult<GdprAnonymizeResponse>> AnonymizeMe(CancellationToken cancellationToken)
        => Ok(await _gdprService.AnonymizeMeAsync(cancellationToken));
}
