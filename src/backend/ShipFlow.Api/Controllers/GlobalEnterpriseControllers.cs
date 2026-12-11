using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Global;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/fx-rates")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class FxRatesController : ControllerBase
{
    private readonly IFxRateService _fxRateService;
    private readonly ICurrentTenantService _tenantService;

    public FxRatesController(IFxRateService fxRateService, ICurrentTenantService tenantService)
    {
        _fxRateService = fxRateService;
        _tenantService = tenantService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CurrencyExchangeRateDto>>> GetRates(CancellationToken cancellationToken)
        => Ok(await _fxRateService.GetRatesAsync(cancellationToken));

    [HasPermission(SystemPermissions.GlobalManage)]
    [HttpPost]
    public async Task<ActionResult<CurrencyExchangeRateDto>> UpsertRate(
        [FromBody] UpsertExchangeRateRequest request,
        CancellationToken cancellationToken)
        => Ok(await _fxRateService.UpsertRateAsync(request, cancellationToken));

    [HasPermission(SystemPermissions.GlobalManage)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteRate(Guid id, CancellationToken cancellationToken)
    {
        await _fxRateService.DeleteRateAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("convert")]
    public async Task<ActionResult<ConvertCurrencyResponse>> Convert(
        [FromQuery] decimal amount,
        [FromQuery] string targetCurrency,
        CancellationToken cancellationToken)
    {
        var companyId = _tenantService.CompanyId ?? Guid.Empty;
        return Ok(await _fxRateService.ConvertAsync(companyId, amount, targetCurrency, cancellationToken));
    }
}

[ApiController]
[Route("api/v1/webhooks")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class WebhooksController : ControllerBase
{
    private readonly IWebhookService _webhookService;

    public WebhooksController(IWebhookService webhookService)
    {
        _webhookService = webhookService;
    }

    [HasPermission(SystemPermissions.GlobalManage)]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WebhookSubscriptionDto>>> GetWebhooks(CancellationToken cancellationToken)
        => Ok(await _webhookService.GetWebhooksAsync(cancellationToken));

    [HasPermission(SystemPermissions.GlobalManage)]
    [HttpPost]
    public async Task<ActionResult<WebhookSubscriptionDto>> CreateWebhook(
        [FromBody] CreateWebhookRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _webhookService.CreateWebhookAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.GlobalManage)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteWebhook(Guid id, CancellationToken cancellationToken)
    {
        await _webhookService.DeleteWebhookAsync(id, cancellationToken);
        return NoContent();
    }

    [HasPermission(SystemPermissions.GlobalManage)]
    [HttpGet("{id:guid}/deliveries")]
    public async Task<ActionResult<IReadOnlyList<WebhookDeliveryLogDto>>> GetDeliveries(Guid id, CancellationToken cancellationToken)
        => Ok(await _webhookService.GetDeliveriesAsync(id, cancellationToken));
}

[ApiController]
[Route("api/v1/api-keys")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class ApiKeysController : ControllerBase
{
    private readonly IApiKeyService _apiKeyService;

    public ApiKeysController(IApiKeyService apiKeyService)
    {
        _apiKeyService = apiKeyService;
    }

    [HasPermission(SystemPermissions.GlobalManage)]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TenantApiKeyDto>>> GetKeys(CancellationToken cancellationToken)
        => Ok(await _apiKeyService.GetKeysAsync(cancellationToken));

    [HasPermission(SystemPermissions.GlobalManage)]
    [HttpPost]
    public async Task<ActionResult<CreateApiKeyResponse>> CreateKey(
        [FromBody] CreateApiKeyRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _apiKeyService.CreateKeyAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.GlobalManage)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> RevokeKey(Guid id, CancellationToken cancellationToken)
    {
        await _apiKeyService.RevokeKeyAsync(id, cancellationToken);
        return NoContent();
    }
}
