using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Global;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Platform;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/companies")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class CompaniesController : ControllerBase
{
    private readonly ICompanyService _companyService;
    private readonly IBrandingService _brandingService;

    public CompaniesController(ICompanyService companyService, IBrandingService brandingService)
    {
        _companyService = companyService;
        _brandingService = brandingService;
    }

    [HttpGet("current")]
    public async Task<ActionResult<CompanyProfileDto>> GetCurrent(CancellationToken cancellationToken)
    {
        return Ok(await _companyService.GetCurrentCompanyAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.CompanyManage)]
    [HttpPut("current")]
    public async Task<ActionResult<CompanyProfileDto>> UpdateCurrent(
        [FromBody] UpdateCompanyProfileRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _companyService.UpdateCurrentCompanyAsync(request, cancellationToken));
    }

    [HttpGet("settings")]
    public async Task<ActionResult<CompanySettingDto>> GetSettings(CancellationToken cancellationToken)
    {
        return Ok(await _companyService.GetSettingsAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.CompanyManage)]
    [HttpPut("settings")]
    public async Task<ActionResult<CompanySettingDto>> UpdateSettings(
        [FromBody] UpdateCompanySettingRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _companyService.UpdateSettingsAsync(request, cancellationToken));
    }

    [HttpGet("subscription")]
    public async Task<ActionResult<CompanySubscriptionDto>> GetSubscription(CancellationToken cancellationToken)
    {
        return Ok(await _companyService.GetSubscriptionAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.CompanyManage)]
    [HttpPost("subscription/upgrade")]
    public async Task<ActionResult<CompanySubscriptionDto>> UpgradeSubscription(
        [FromBody] UpgradeSubscriptionRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _companyService.UpgradeSubscriptionAsync(request, cancellationToken));
    }

    [HttpGet("branding")]
    public async Task<ActionResult<CompanyBrandingDto>> GetBranding(CancellationToken cancellationToken)
        => Ok(await _brandingService.GetBrandingAsync(cancellationToken));

    [HasPermission(SystemPermissions.CompanyManage)]
    [HttpPut("branding")]
    public async Task<ActionResult<CompanyBrandingDto>> UpdateBranding(
        [FromBody] UpdateCompanyBrandingRequest request,
        CancellationToken cancellationToken)
        => Ok(await _brandingService.UpdateBrandingAsync(request, cancellationToken));
}

[ApiController]
[Route("api/v1/subscriptions")]
public sealed class SubscriptionsController : ControllerBase
{
    private readonly IPlatformService _platformService;
    private readonly ICompanyService _companyService;

    public SubscriptionsController(IPlatformService platformService, ICompanyService companyService)
    {
        _platformService = platformService;
        _companyService = companyService;
    }

    [AllowAnonymous]
    [HttpGet("plans")]
    public async Task<ActionResult<IReadOnlyList<SubscriptionPlanDto>>> GetPlans(CancellationToken cancellationToken)
    {
        return Ok(await _platformService.GetPlansAsync(cancellationToken));
    }

    [Authorize(Policy = "TenantAuthenticated")]
    [HttpGet("current")]
    public async Task<ActionResult<CompanySubscriptionDto>> GetCurrent(CancellationToken cancellationToken)
    {
        return Ok(await _companyService.GetSubscriptionAsync(cancellationToken));
    }

    [HasPermission(SystemPermissions.CompanyManage)]
    [HttpPost("checkout")]
    public async Task<ActionResult<CompanySubscriptionDto>> Checkout(
        [FromBody] UpgradeSubscriptionRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _companyService.UpgradeSubscriptionAsync(request, cancellationToken));
    }

    [HasPermission(SystemPermissions.CompanyManage)]
    [HttpPost("cancel")]
    public async Task<ActionResult<CompanySubscriptionDto>> Cancel(CancellationToken cancellationToken)
    {
        return Ok(await _companyService.CancelSubscriptionAsync(cancellationToken));
    }
}
