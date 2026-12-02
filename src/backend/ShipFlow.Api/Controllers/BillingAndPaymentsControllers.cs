using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShipFlow.Api.Authorization;
using ShipFlow.Application.Billing;
using ShipFlow.Application.Common.Models;
using ShipFlow.Domain.Constants;

namespace ShipFlow.Api.Controllers;

[ApiController]
[Route("api/v1/invoices")]
[Authorize(Policy = "TenantAuthenticated")]
public sealed class InvoicesController : ControllerBase
{
    private readonly IInvoiceService _invoiceService;

    public InvoicesController(IInvoiceService invoiceService)
    {
        _invoiceService = invoiceService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<InvoiceDto>>> GetInvoices(
        [FromQuery] Guid? customerId,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _invoiceService.GetInvoicesAsync(customerId, status, page, pageSize, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<InvoiceDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.GetInvoiceByIdAsync(id, cancellationToken));
    }

    [HasPermission(SystemPermissions.BillingInvoice)]
    [HttpPost]
    public async Task<ActionResult<InvoiceDto>> Create(
        [FromBody] CreateInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _invoiceService.CreateInvoiceAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HasPermission(SystemPermissions.BillingInvoice)]
    [HttpPost("consolidate")]
    public async Task<ActionResult<InvoiceDto>> Consolidate(
        [FromBody] ConsolidateInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _invoiceService.ConsolidateInvoicesAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> DownloadPdf(Guid id, CancellationToken cancellationToken)
    {
        var bytes = await _invoiceService.GetInvoicePdfAsync(id, cancellationToken);
        return File(bytes, "text/html", $"invoice-{id:N}.html");
    }

    [HasPermission(SystemPermissions.BillingInvoice)]
    [HttpPost("{id:guid}/void")]
    public async Task<ActionResult<InvoiceDto>> Void(
        Guid id,
        [FromBody] VoidInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _invoiceService.VoidInvoiceAsync(id, request, cancellationToken));
    }
}

[ApiController]
[Route("api/v1/payments")]
public sealed class PaymentsController : ControllerBase
{
    private readonly IPaymentAndCodService _paymentService;

    public PaymentsController(IPaymentAndCodService paymentService)
    {
        _paymentService = paymentService;
    }

    [Authorize(Policy = "TenantAuthenticated")]
    [HasPermission(SystemPermissions.PaymentRecord)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<PaymentDto>>> GetPayments(
        [FromQuery] Guid? invoiceId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _paymentService.GetPaymentsAsync(invoiceId, page, pageSize, cancellationToken));
    }

    [Authorize(Policy = "TenantAuthenticated")]
    [HasPermission(SystemPermissions.PaymentRecord)]
    [HttpPost]
    public async Task<ActionResult<PaymentDto>> RecordPayment(
        [FromBody] RecordPaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var created = await _paymentService.RecordPaymentAsync(request, idempotencyKey, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [Authorize(Policy = "TenantAuthenticated")]
    [HttpPost("online-checkout")]
    public async Task<ActionResult<OnlineCheckoutResponse>> OnlineCheckout(
        [FromBody] OnlineCheckoutRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.CreateOnlineCheckoutAsync(request, cancellationToken));
    }

    [AllowAnonymous]
    [HttpPost("webhook")]
    public async Task<ActionResult<PaymentDto>> Webhook(
        [FromBody] PaymentWebhookRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.HandleWebhookAsync(request, cancellationToken));
    }

    [Authorize(Policy = "TenantAuthenticated")]
    [HasPermission(SystemPermissions.CodReconcile)]
    [HttpGet("cod")]
    public async Task<ActionResult<PagedResult<CodTransactionDto>>> GetCodTransactions(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _paymentService.GetCodTransactionsAsync(status, page, pageSize, cancellationToken));
    }

    [Authorize(Policy = "TenantAuthenticated")]
    [HasPermission(SystemPermissions.CodReconcile)]
    [HttpPost("cod/{id:guid}/settle-branch")]
    public async Task<ActionResult<CodTransactionDto>> SettleAtBranch(
        Guid id,
        [FromBody] SettleCodBranchRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.SettleAtBranchAsync(id, request, cancellationToken));
    }

    [Authorize(Policy = "TenantAuthenticated")]
    [HasPermission(SystemPermissions.CodReconcile)]
    [HttpPost("cod/remit-shipper")]
    public async Task<ActionResult<IReadOnlyList<CodTransactionDto>>> RemitToShipper(
        [FromBody] RemitCodShipperRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.RemitToShipperAsync(request, cancellationToken));
    }
}
