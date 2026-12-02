using FluentValidation;
using ShipFlow.Application.Common.Models;

namespace ShipFlow.Application.Billing;

public sealed record InvoiceItemDto(Guid Id, Guid ShipmentId, string Description, decimal FreightAmount, decimal TaxAmount, decimal LineTotal);

public sealed record InvoiceDto(
    Guid Id,
    string InvoiceNumber,
    Guid CustomerId,
    decimal Subtotal,
    decimal TaxAmount,
    decimal GrandTotal,
    decimal PaidAmount,
    string Status,
    DateTime IssuedAtUtc,
    DateTime DueAtUtc,
    string? VoidReason,
    IReadOnlyList<InvoiceItemDto> Items);

public sealed record CreateInvoiceRequest(Guid CustomerId, IReadOnlyList<Guid> ShipmentIds, int DueDays = 15, bool AsDraft = false);
public sealed record ConsolidateInvoiceRequest(Guid CustomerId, DateTime? FromUtc = null, DateTime? ToUtc = null, int DueDays = 30);
public sealed record VoidInvoiceRequest(string Reason);

public sealed record PaymentDto(
    Guid Id,
    Guid InvoiceId,
    decimal Amount,
    string PaymentMethod,
    string ReferenceNumber,
    string Status,
    DateTime PaidAtUtc);

public sealed record RecordPaymentRequest(Guid InvoiceId, decimal Amount, string PaymentMethod, string ReferenceNumber);
public sealed record OnlineCheckoutRequest(Guid InvoiceId);
public sealed record OnlineCheckoutResponse(string GatewayReference, string CheckoutUrl, string Signature);
public sealed record PaymentWebhookRequest(Guid InvoiceId, decimal Amount, string GatewayReference, string Signature, string Status);

public sealed record CodTransactionDto(
    Guid Id,
    Guid ShipmentId,
    string AwbNumber,
    decimal ExpectedCodAmount,
    decimal CollectedAmount,
    string CollectionMethod,
    string CodStatus,
    DateTime? CollectedAtUtc,
    string? BranchSettlementRef,
    DateTime? SettledAtBranchUtc,
    string? ShipperRemittanceRef,
    DateTime? RemittedAtUtc);

public sealed record SettleCodBranchRequest(string BranchSettlementRef);
public sealed record RemitCodShipperRequest(IReadOnlyList<Guid> CodTransactionIds, string ShipperRemittanceRef);

public interface IInvoiceService
{
    Task<PagedResult<InvoiceDto>> GetInvoicesAsync(Guid? customerId, string? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<InvoiceDto> GetInvoiceByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InvoiceDto> CreateInvoiceAsync(CreateInvoiceRequest request, CancellationToken cancellationToken = default);
    Task<InvoiceDto> ConsolidateInvoicesAsync(ConsolidateInvoiceRequest request, CancellationToken cancellationToken = default);
    Task<byte[]> GetInvoicePdfAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InvoiceDto> VoidInvoiceAsync(Guid id, VoidInvoiceRequest request, CancellationToken cancellationToken = default);
}

public interface IPaymentAndCodService
{
    Task<PagedResult<PaymentDto>> GetPaymentsAsync(Guid? invoiceId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<PaymentDto> RecordPaymentAsync(RecordPaymentRequest request, Guid? idempotencyKey, CancellationToken cancellationToken = default);
    Task<OnlineCheckoutResponse> CreateOnlineCheckoutAsync(OnlineCheckoutRequest request, CancellationToken cancellationToken = default);
    Task<PaymentDto> HandleWebhookAsync(PaymentWebhookRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<CodTransactionDto>> GetCodTransactionsAsync(string? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<CodTransactionDto> SettleAtBranchAsync(Guid codTransactionId, SettleCodBranchRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CodTransactionDto>> RemitToShipperAsync(RemitCodShipperRequest request, CancellationToken cancellationToken = default);
}

public sealed class CreateInvoiceRequestValidator : AbstractValidator<CreateInvoiceRequest>
{
    public CreateInvoiceRequestValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.ShipmentIds).NotEmpty();
        RuleFor(x => x.DueDays).GreaterThanOrEqualTo(0);
    }
}

public sealed class VoidInvoiceRequestValidator : AbstractValidator<VoidInvoiceRequest>
{
    public VoidInvoiceRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

public sealed class RecordPaymentRequestValidator : AbstractValidator<RecordPaymentRequest>
{
    public RecordPaymentRequestValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.PaymentMethod).Must(m => m is "ONLINE_GATEWAY" or "CASH" or "BANK_TRANSFER" or "CHEQUE" or "CREDIT_LEDGER");
        RuleFor(x => x.ReferenceNumber).NotEmpty().MaximumLength(150);
    }
}

public sealed class SettleCodBranchRequestValidator : AbstractValidator<SettleCodBranchRequest>
{
    public SettleCodBranchRequestValidator()
    {
        RuleFor(x => x.BranchSettlementRef).NotEmpty().MaximumLength(120);
    }
}

public sealed class RemitCodShipperRequestValidator : AbstractValidator<RemitCodShipperRequest>
{
    public RemitCodShipperRequestValidator()
    {
        RuleFor(x => x.CodTransactionIds).NotEmpty();
        RuleFor(x => x.ShipperRemittanceRef).NotEmpty().MaximumLength(120);
    }
}
