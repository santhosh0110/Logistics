using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Rating;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/rates")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class RatesController : ControllerBase
{
    private readonly IRateService _rateService;

    public RatesController(IRateService rateService)
    {
        _rateService = rateService;
    }

    [HttpGet("service-types")]
    public async Task<ActionResult<IReadOnlyList<ServiceTypeDto>>> GetServiceTypes(CancellationToken cancellationToken)
    {
        return Ok(await _rateService.GetServiceTypesAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.RateManage)]
    [HttpPost("service-types")]
    public async Task<ActionResult<ServiceTypeDto>> CreateServiceType(
        [FromBody] CreateServiceTypeRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _rateService.CreateServiceTypeAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("rate-cards")]
    public async Task<ActionResult<IReadOnlyList<RateCardDto>>> GetRateCards(CancellationToken cancellationToken)
    {
        return Ok(await _rateService.GetRateCardsAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.RateManage)]
    [HttpPost("rate-cards")]
    public async Task<ActionResult<RateCardDto>> CreateRateCard(
        [FromBody] CreateRateCardRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _rateService.CreateRateCardAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.RateManage)]
    [HttpPut("rate-cards/{id:guid}")]
    public async Task<ActionResult<RateCardDto>> UpdateRateCard(
        Guid id,
        [FromBody] UpdateRateCardRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _rateService.UpdateRateCardAsync(id, request, cancellationToken));
    }

    [HttpPost("estimate")]
    public async Task<ActionResult<RateEstimateResponse>> Estimate(
        [FromBody] RateEstimateRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _rateService.EstimateAsync(request, cancellationToken));
    }
}
