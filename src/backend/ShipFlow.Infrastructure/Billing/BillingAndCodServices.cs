using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Billing;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Entities.Billing;
using ShipFlow.Domain.Entities.Security;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Billing;

public sealed class MockSignedPaymentGateway : IPaymentGateway
{
    private const string DevWebhookSecret = "ShipFlow-Mock-Gateway-Secret-2026";

    public Task<PaymentCheckoutResult> CreateCheckoutAsync(
        PaymentCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        var gatewayRef = $"PG-{Guid.NewGuid():N}"[..18].ToUpperInvariant();
        var signature = ComputeSignature(request.ReferenceId, request.Amount, gatewayRef);
        var url = $"https://checkout.shipflow.local/pay?ref={gatewayRef}&sig={signature}";
        return Task.FromResult(new PaymentCheckoutResult(gatewayRef, url));
    }

    public static string ComputeSignature(string referenceId, decimal amount, string gatewayReference)
    {
        var payload = $"{referenceId}:{amount:0.00}:{gatewayReference}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(DevWebhookSecret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));
    }
}

public sealed class LocalHtmlPdfGenerator : IPdfGenerator
{
    public byte[] GenerateFromHtml(string htmlContent) =>
        Encoding.UTF8.GetBytes(htmlContent);
}

public sealed class InvoiceService : IInvoiceService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IPdfGenerator _pdfGenerator;
    private readonly IDateTimeProvider _dateTimeProvider;

    public InvoiceService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ICurrentUserService currentUserService,
        ISubscriptionGuard subscriptionGuard,
        IPdfGenerator pdfGenerator,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _currentUserService = currentUserService;
        _subscriptionGuard = subscriptionGuard;
        _pdfGenerator = pdfGenerator;
        _dateTimeProvider = dateTimeProvider;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    public async Task<PagedResult<InvoiceDto>> GetInvoicesAsync(
        Guid? customerId,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Invoices.Include(i => i.Items).AsNoTracking();

        if (string.Equals(_currentUserService.UserType, nameof(UserType.CUSTOMER), StringComparison.OrdinalIgnoreCase))
        {
            var userId = _currentUserService.UserId;
            var myCustomerId = await _dbContext.Customers.Where(c => c.UserId == userId).Select(c => c.Id).FirstOrDefaultAsync(cancellationToken);
            query = query.Where(i => i.CustomerId == myCustomerId);
        }
        else if (customerId.HasValue)
        {
            query = query.Where(i => i.CustomerId == customerId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<InvoiceStatus>(status, true, out var parsed))
        {
            query = query.Where(i => i.Status == parsed);
        }

        var total = await query.CountAsync(cancellationToken);
        var invoices = await query
            .OrderByDescending(i => i.IssuedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<InvoiceDto>(invoices.Select(MapInvoice).ToList(), page, pageSize, total);
    }

    public async Task<InvoiceDto> GetInvoiceByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var invoice = await _dbContext.Invoices
            .Include(i => i.Items)
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException($"Invoice '{id}' not found.");

        if (string.Equals(_currentUserService.UserType, nameof(UserType.CUSTOMER), StringComparison.OrdinalIgnoreCase))
        {
            var userId = _currentUserService.UserId;
            var owns = await _dbContext.Customers.AnyAsync(c => c.Id == invoice.CustomerId && c.UserId == userId, cancellationToken);
            if (!owns)
            {
                throw new NotFoundDomainException($"Invoice '{id}' not found.");
            }
        }

        return MapInvoice(invoice);
    }

    public async Task<InvoiceDto> CreateInvoiceAsync(CreateInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var customer = await _dbContext.Customers.FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken)
            ?? throw new NotFoundDomainException($"Customer '{request.CustomerId}' not found.");

        var distinctIds = request.ShipmentIds.Distinct().ToList();
        var shipments = await _dbContext.Shipments
            .Where(s => distinctIds.Contains(s.Id) && s.CustomerId == customer.Id)
            .ToListAsync(cancellationToken);

        if (shipments.Count != distinctIds.Count)
        {
            throw new ValidationDomainException("One or more shipments do not exist or do not belong to the customer.");
        }

        return await BuildAndPersistInvoiceAsync(companyId, customer.Id, shipments, request.DueDays, request.AsDraft, cancellationToken);
    }

    public async Task<InvoiceDto> ConsolidateInvoicesAsync(ConsolidateInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var customer = await _dbContext.Customers.FirstOrDefaultAsync(c => c.Id == request.CustomerId, cancellationToken)
            ?? throw new NotFoundDomainException($"Customer '{request.CustomerId}' not found.");

        var billedShipmentIds = await _dbContext.InvoiceItems
            .Join(_dbContext.Invoices, ii => ii.InvoiceId, i => i.Id, (ii, i) => new { ii.ShipmentId, i.Status })
            .Where(x => x.Status != InvoiceStatus.VOID)
            .Select(x => x.ShipmentId)
            .ToListAsync(cancellationToken);

        var query = _dbContext.Shipments
            .Where(s => s.CustomerId == customer.Id &&
                        s.PaymentMode == PaymentMode.CREDIT_ACCOUNT &&
                        s.CurrentStatus != ShipmentStatus.CANCELLED &&
                        !billedShipmentIds.Contains(s.Id));

        if (request.FromUtc.HasValue)
        {
            query = query.Where(s => s.BookedAtUtc >= request.FromUtc.Value);
        }

        if (request.ToUtc.HasValue)
        {
            query = query.Where(s => s.BookedAtUtc <= request.ToUtc.Value);
        }

        var shipments = await query.ToListAsync(cancellationToken);
        if (shipments.Count == 0)
        {
            throw new ValidationDomainException("No unbilled CREDIT_ACCOUNT shipments found for consolidation.");
        }

        return await BuildAndPersistInvoiceAsync(companyId, customer.Id, shipments, request.DueDays, asDraft: false, cancellationToken);
    }

    public async Task<byte[]> GetInvoicePdfAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var invoice = await GetInvoiceByIdAsync(id, cancellationToken);
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html><body>");
        sb.Append($"<h1>Invoice {WebUtility.HtmlEncode(invoice.InvoiceNumber)}</h1>");
        sb.Append($"<p>Status: {invoice.Status} | Issued: {invoice.IssuedAtUtc:u} | Due: {invoice.DueAtUtc:u}</p>");
        sb.Append("<table><thead><tr><th>Description</th><th>Freight</th><th>Tax</th><th>Total</th></tr></thead><tbody>");
        foreach (var item in invoice.Items)
        {
            sb.Append($"<tr><td>{WebUtility.HtmlEncode(item.Description)}</td><td>{item.FreightAmount:0.00}</td><td>{item.TaxAmount:0.00}</td><td>{item.LineTotal:0.00}</td></tr>");
        }
        sb.Append($"</tbody></table><p><strong>Subtotal:</strong> {invoice.Subtotal:0.00} | <strong>Tax:</strong> {invoice.TaxAmount:0.00} | <strong>Grand Total:</strong> {invoice.GrandTotal:0.00}</p>");
        sb.Append("</body></html>");
        return _pdfGenerator.GenerateFromHtml(sb.ToString());
    }

    public async Task<InvoiceDto> VoidInvoiceAsync(Guid id, VoidInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var invoice = await _dbContext.Invoices
            .Include(i => i.Items)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException($"Invoice '{id}' not found.");

        if (invoice.Status == InvoiceStatus.VOID)
        {
            throw new ConflictDomainException("Invoice is already VOID.", "INVOICE_ALREADY_VOID");
        }

        if (invoice.PaidAmount > 0m)
        {
            throw new ConflictDomainException("Cannot void an invoice with recorded payments.", "INVOICE_HAS_PAYMENTS");
        }

        invoice.Status = InvoiceStatus.VOID;
        invoice.VoidReason = request.Reason.Trim();

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = _currentUserService.UserId,
            Action = "INVOICE_VOIDED",
            EntityType = nameof(Invoice),
            EntityId = invoice.Id.ToString(),
            CreatedAtUtc = _dateTimeProvider.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapInvoice(invoice);
    }

    private async Task<InvoiceDto> BuildAndPersistInvoiceAsync(
        Guid companyId,
        Guid customerId,
        IReadOnlyList<Shipment> shipments,
        int dueDays,
        bool asDraft,
        CancellationToken cancellationToken)
    {
        var shipmentIds = shipments.Select(s => s.Id).ToList();
        var alreadyInvoiced = await _dbContext.InvoiceItems
            .Join(_dbContext.Invoices, ii => ii.InvoiceId, i => i.Id, (ii, i) => new { ii.ShipmentId, i.Status })
            .AnyAsync(x => shipmentIds.Contains(x.ShipmentId) && x.Status != InvoiceStatus.VOID, cancellationToken);

        if (alreadyInvoiced)
        {
            throw new ConflictDomainException("One or more shipments are already billed on an active invoice.", "SHIPMENT_ALREADY_INVOICED");
        }

        var utcNow = _dateTimeProvider.UtcNow;
        var subtotal = decimal.Round(shipments.Sum(s => s.FreightCharge), 2, MidpointRounding.AwayFromZero);
        var tax = decimal.Round(shipments.Sum(s => s.TaxAmount), 2, MidpointRounding.AwayFromZero);
        var grandTotal = decimal.Round(subtotal + tax, 2, MidpointRounding.AwayFromZero);

        var invoice = new Invoice
        {
            CompanyId = companyId,
            InvoiceNumber = $"INV-{utcNow:yyMM}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
            CustomerId = customerId,
            Subtotal = subtotal,
            TaxAmount = tax,
            GrandTotal = grandTotal,
            PaidAmount = 0m,
            Status = asDraft ? InvoiceStatus.DRAFT : InvoiceStatus.ISSUED,
            IssuedAtUtc = utcNow,
            DueAtUtc = utcNow.AddDays(dueDays),
            RowVersion = Guid.NewGuid().ToByteArray(),
            Items = shipments.Select(s => new InvoiceItem
            {
                CompanyId = companyId,
                ShipmentId = s.Id,
                Description = $"Shipment {s.AwbNumber} ({s.ChargeableWeightKg:0.###} kg)",
                FreightAmount = s.FreightCharge,
                TaxAmount = s.TaxAmount,
                LineTotal = s.TotalAmount
            }).ToList()
        };

        _dbContext.Invoices.Add(invoice);
        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = _currentUserService.UserId,
            Action = "INVOICE_CREATED",
            EntityType = nameof(Invoice),
            EntityId = invoice.Id.ToString(),
            CreatedAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapInvoice(invoice);
    }

    private static InvoiceDto MapInvoice(Invoice i) => new(
        i.Id,
        i.InvoiceNumber,
        i.CustomerId,
        i.Subtotal,
        i.TaxAmount,
        i.GrandTotal,
        i.PaidAmount,
        i.Status.ToString(),
        i.IssuedAtUtc,
        i.DueAtUtc,
        i.VoidReason,
        i.Items.Select(item => new InvoiceItemDto(
            item.Id, item.ShipmentId, item.Description, item.FreightAmount, item.TaxAmount, item.LineTotal)).ToArray());
}

public sealed class PaymentAndCodService : IPaymentAndCodService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IBranchAccessValidator _branchAccessValidator;
    private readonly ISubscriptionGuard _subscriptionGuard;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IDateTimeProvider _dateTimeProvider;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public PaymentAndCodService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ICurrentUserService currentUserService,
        IBranchAccessValidator branchAccessValidator,
        ISubscriptionGuard subscriptionGuard,
        IPaymentGateway paymentGateway,
        IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _currentUserService = currentUserService;
        _branchAccessValidator = branchAccessValidator;
        _subscriptionGuard = subscriptionGuard;
        _paymentGateway = paymentGateway;
        _dateTimeProvider = dateTimeProvider;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    public async Task<PagedResult<PaymentDto>> GetPaymentsAsync(
        Guid? invoiceId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Payments.AsNoTracking();
        if (invoiceId.HasValue)
        {
            query = query.Where(p => p.InvoiceId == invoiceId.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(p => p.PaidAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new PaymentDto(p.Id, p.InvoiceId, p.Amount, p.PaymentMethod, p.ReferenceNumber, p.Status, p.PaidAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<PaymentDto>(items, page, pageSize, total);
    }

    public async Task<PaymentDto> RecordPaymentAsync(
        RecordPaymentRequest request,
        Guid? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        if (idempotencyKey.HasValue)
        {
            var existing = await _dbContext.IdempotencyRecords.AsNoTracking()
                .FirstOrDefaultAsync(r => r.ClientOperationId == idempotencyKey.Value, cancellationToken);
            if (existing is not null)
            {
                var cached = JsonSerializer.Deserialize<PaymentDto>(existing.ResponseBodyJson, JsonOptions);
                if (cached is not null)
                {
                    return cached;
                }
            }
        }

        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        return await ApplyPaymentInternalAsync(companyId, request.InvoiceId, request.Amount, request.PaymentMethod, request.ReferenceNumber, idempotencyKey, cancellationToken);
    }

    public async Task<OnlineCheckoutResponse> CreateOnlineCheckoutAsync(
        OnlineCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        var invoice = await _dbContext.Invoices.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw new NotFoundDomainException($"Invoice '{request.InvoiceId}' not found.");

        if (invoice.Status is InvoiceStatus.VOID or InvoiceStatus.PAID)
        {
            throw new ConflictDomainException($"Invoice '{invoice.InvoiceNumber}' is {invoice.Status}.", "INVOICE_NOT_PAYABLE");
        }

        var company = await _dbContext.Companies.AsNoTracking().FirstAsync(c => c.Id == companyId, cancellationToken);
        var remaining = decimal.Round(invoice.GrandTotal - invoice.PaidAmount, 2, MidpointRounding.AwayFromZero);

        var checkout = await _paymentGateway.CreateCheckoutAsync(
            new PaymentCheckoutRequest(companyId, remaining, company.CurrencyCode, invoice.Id.ToString(), $"Invoice {invoice.InvoiceNumber}"),
            cancellationToken);

        var sig = MockSignedPaymentGateway.ComputeSignature(invoice.Id.ToString(), remaining, checkout.GatewayReference);
        return new OnlineCheckoutResponse(checkout.GatewayReference, checkout.CheckoutUrl, sig);
    }

    public async Task<PaymentDto> HandleWebhookAsync(PaymentWebhookRequest request, CancellationToken cancellationToken = default)
    {
        var expectedSig = MockSignedPaymentGateway.ComputeSignature(request.InvoiceId.ToString(), request.Amount, request.GatewayReference);
        if (!string.Equals(expectedSig, request.Signature, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedDomainException("Invalid payment webhook signature.", "INVALID_WEBHOOK_SIGNATURE");
        }

        var invoice = await _dbContext.Invoices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw new NotFoundDomainException($"Invoice '{request.InvoiceId}' not found.");

        if (!string.Equals(request.Status, "SUCCEEDED", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationDomainException("Webhook payment status is not SUCCEEDED.");
        }

        return await ApplyPaymentInternalAsync(
            invoice.CompanyId, invoice.Id, request.Amount, "ONLINE_GATEWAY", request.GatewayReference, null, cancellationToken);
    }

    public async Task<PagedResult<CodTransactionDto>> GetCodTransactionsAsync(
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.CodTransactions.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CodStatus>(status, true, out var parsed))
        {
            query = query.Where(c => c.CodStatus == parsed);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(c => c.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Join(_dbContext.Shipments.AsNoTracking(), c => c.ShipmentId, s => s.Id, (c, s) => new CodTransactionDto(
                c.Id, c.ShipmentId, s.AwbNumber, c.ExpectedCodAmount, c.CollectedAmount,
                c.CollectionMethod, c.CodStatus.ToString(), c.CollectedAtUtc,
                c.BranchSettlementRef, c.SettledAtBranchUtc, c.ShipperRemittanceRef, c.RemittedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<CodTransactionDto>(items, page, pageSize, total);
    }

    public async Task<CodTransactionDto> SettleAtBranchAsync(
        Guid codTransactionId,
        SettleCodBranchRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var cod = await _dbContext.CodTransactions.FirstOrDefaultAsync(c => c.Id == codTransactionId, cancellationToken)
            ?? throw new NotFoundDomainException($"COD transaction '{codTransactionId}' not found.");

        var shipment = await _dbContext.Shipments.FirstOrDefaultAsync(s => s.Id == cod.ShipmentId, cancellationToken)
            ?? throw new NotFoundDomainException("Linked shipment not found.");

        await _branchAccessValidator.EnsureBranchAccessAsync(shipment.DestinationBranchId, cancellationToken);

        if (cod.CodStatus != CodStatus.COLLECTED_BY_AGENT)
        {
            throw new ConflictDomainException($"COD transaction must be COLLECTED_BY_AGENT to settle at branch (current: {cod.CodStatus}).", "INVALID_COD_STAGE");
        }

        var utcNow = _dateTimeProvider.UtcNow;
        cod.CodStatus = CodStatus.SETTLED_AT_BRANCH;
        cod.BranchSettlementRef = request.BranchSettlementRef.Trim();
        cod.SettledAtBranchUtc = utcNow;
        cod.SettledByUserId = _currentUserService.UserId;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = _currentUserService.UserId,
            Action = "COD_SETTLED_AT_BRANCH",
            EntityType = nameof(CodTransaction),
            EntityId = cod.Id.ToString(),
            CreatedAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new CodTransactionDto(
            cod.Id, cod.ShipmentId, shipment.AwbNumber, cod.ExpectedCodAmount, cod.CollectedAmount,
            cod.CollectionMethod, cod.CodStatus.ToString(), cod.CollectedAtUtc,
            cod.BranchSettlementRef, cod.SettledAtBranchUtc, cod.ShipperRemittanceRef, cod.RemittedAtUtc);
    }

    public async Task<IReadOnlyList<CodTransactionDto>> RemitToShipperAsync(
        RemitCodShipperRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var ids = request.CodTransactionIds.Distinct().ToList();
        var transactions = await _dbContext.CodTransactions
            .Where(c => ids.Contains(c.Id))
            .ToListAsync(cancellationToken);

        if (transactions.Count != ids.Count)
        {
            throw new NotFoundDomainException("One or more COD transactions were not found.");
        }

        if (transactions.Any(t => t.CodStatus != CodStatus.SETTLED_AT_BRANCH))
        {
            throw new ConflictDomainException("All COD transactions must be SETTLED_AT_BRANCH before shipper remittance.", "INVALID_COD_STAGE");
        }

        var shipmentIds = transactions.Select(t => t.ShipmentId).ToList();
        var shipments = await _dbContext.Shipments
            .Where(s => shipmentIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var utcNow = _dateTimeProvider.UtcNow;
        var results = new List<CodTransactionDto>(transactions.Count);

        foreach (var cod in transactions)
        {
            cod.CodStatus = CodStatus.REMITTED_TO_SHIPPER;
            cod.ShipperRemittanceRef = request.ShipperRemittanceRef.Trim();
            cod.RemittedAtUtc = utcNow;
            cod.RemittedByUserId = _currentUserService.UserId;

            if (shipments.TryGetValue(cod.ShipmentId, out var shipment))
            {
                shipment.PaymentStatus = PaymentStatus.PAID;
                results.Add(new CodTransactionDto(
                    cod.Id, cod.ShipmentId, shipment.AwbNumber, cod.ExpectedCodAmount, cod.CollectedAmount,
                    cod.CollectionMethod, cod.CodStatus.ToString(), cod.CollectedAtUtc,
                    cod.BranchSettlementRef, cod.SettledAtBranchUtc, cod.ShipperRemittanceRef, cod.RemittedAtUtc));
            }
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            CompanyId = companyId,
            ActorUserId = _currentUserService.UserId,
            Action = "COD_REMITTED_TO_SHIPPER",
            EntityType = nameof(CodTransaction),
            EntityId = request.ShipperRemittanceRef.Trim(),
            CreatedAtUtc = utcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        return results;
    }

    private async Task<PaymentDto> ApplyPaymentInternalAsync(
        Guid companyId,
        Guid invoiceId,
        decimal amount,
        string paymentMethod,
        string referenceNumber,
        Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var invoice = await _dbContext.Invoices
            .IgnoreQueryFilters()
            .Include(i => i.Items)
            .FirstOrDefaultAsync(i => i.Id == invoiceId && i.CompanyId == companyId, cancellationToken)
            ?? throw new NotFoundDomainException($"Invoice '{invoiceId}' not found.");

        if (invoice.Status is InvoiceStatus.VOID or InvoiceStatus.PAID)
        {
            throw new ConflictDomainException($"Cannot record payment on invoice with status {invoice.Status}.", "INVOICE_NOT_PAYABLE");
        }

        var roundedAmount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (invoice.PaidAmount + roundedAmount > invoice.GrandTotal)
        {
            throw new ValidationDomainException("Payment amount exceeds remaining invoice balance.");
        }

        var utcNow = _dateTimeProvider.UtcNow;
        var payment = new Payment
        {
            CompanyId = companyId,
            InvoiceId = invoice.Id,
            Amount = roundedAmount,
            PaymentMethod = paymentMethod.Trim().ToUpperInvariant(),
            ReferenceNumber = referenceNumber.Trim(),
            Status = "SUCCEEDED",
            PaidAtUtc = utcNow,
            RecordedByUserId = _currentUserService.UserId
        };

        _dbContext.Payments.Add(payment);

        invoice.PaidAmount = decimal.Round(invoice.PaidAmount + roundedAmount, 2, MidpointRounding.AwayFromZero);
        invoice.Status = invoice.PaidAmount >= invoice.GrandTotal ? InvoiceStatus.PAID : InvoiceStatus.PARTIALLY_PAID;

        var shipmentIds = invoice.Items.Select(i => i.ShipmentId).ToList();
        if (shipmentIds.Count > 0)
        {
            var shipments = await _dbContext.Shipments
                .IgnoreQueryFilters()
                .Where(s => s.CompanyId == companyId && shipmentIds.Contains(s.Id))
                .ToListAsync(cancellationToken);

            foreach (var shipment in shipments)
            {
                shipment.PaymentStatus = invoice.Status == InvoiceStatus.PAID
                    ? PaymentStatus.PAID
                    : PaymentStatus.PARTIALLY_PAID;
            }
        }

        var dto = new PaymentDto(
            payment.Id, payment.InvoiceId, payment.Amount, payment.PaymentMethod,
            payment.ReferenceNumber, payment.Status, payment.PaidAtUtc);

        if (idempotencyKey.HasValue)
        {
            _dbContext.IdempotencyRecords.Add(new IdempotencyRecord
            {
                CompanyId = companyId,
                ClientOperationId = idempotencyKey.Value,
                OperationType = "PAYMENT_RECORD",
                ResponseCode = 201,
                ResponseBodyJson = JsonSerializer.Serialize(dto, JsonOptions)
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return dto;
    }
}
