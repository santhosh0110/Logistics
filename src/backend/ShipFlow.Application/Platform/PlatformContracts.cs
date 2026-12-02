using FluentValidation;
using ShipFlow.Application.Common.Models;

namespace ShipFlow.Application.Platform;

public sealed record SubscriptionPlanDto(
    Guid Id,
    string Code,
    string Name,
    decimal MonthlyPrice,
    decimal AnnualPrice,
    int MaxBranches,
    int MaxUsers,
    int MaxMonthlyShipments,
    bool IsActive);

public sealed record CreatePlanRequest(
    string Code,
    string Name,
    decimal MonthlyPrice,
    decimal AnnualPrice,
    int MaxBranches,
    int MaxUsers,
    int MaxMonthlyShipments);

public sealed record CompanySummaryDto(
    Guid Id,
    string CompanyCode,
    string LegalName,
    string DisplayName,
    string AwbPrefix,
    string ContactEmail,
    string Country,
    string CurrencyCode,
    string Status,
    string? PlanCode,
    string? SubscriptionStatus,
    DateTime CreatedAtUtc);

public sealed record CompanyDecisionRequest(string? Reason);

public sealed record PlatformAnalyticsDto(
    int TotalCompanies,
    int ActiveCompanies,
    int PendingCompanies,
    int SuspendedCompanies,
    int ActiveSubscriptions,
    decimal EstimatedMonthlyRecurringRevenue);

public sealed record SupportTicketDto(
    Guid Id,
    Guid CompanyId,
    Guid CreatedByUserId,
    string Subject,
    string Description,
    string Status,
    string Priority,
    string? ResolutionNotes,
    DateTime CreatedAtUtc,
    DateTime? ResolvedAtUtc);

public sealed record UpdateSupportTicketRequest(string Status, string? ResolutionNotes);

public interface IPlatformService
{
    Task<IReadOnlyList<SubscriptionPlanDto>> GetPlansAsync(CancellationToken cancellationToken = default);
    Task<SubscriptionPlanDto> CreatePlanAsync(CreatePlanRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<CompanySummaryDto>> GetCompaniesAsync(string? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task ApproveCompanyAsync(Guid companyId, CancellationToken cancellationToken = default);
    Task RejectCompanyAsync(Guid companyId, CompanyDecisionRequest request, CancellationToken cancellationToken = default);
    Task SuspendCompanyAsync(Guid companyId, CompanyDecisionRequest request, CancellationToken cancellationToken = default);
    Task ReactivateCompanyAsync(Guid companyId, CancellationToken cancellationToken = default);
    Task<PlatformAnalyticsDto> GetAnalyticsAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<SupportTicketDto>> GetSupportTicketsAsync(string? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<SupportTicketDto> UpdateSupportTicketAsync(Guid ticketId, UpdateSupportTicketRequest request, CancellationToken cancellationToken = default);
}

public sealed class CreatePlanRequestValidator : AbstractValidator<CreatePlanRequest>
{
    public CreatePlanRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.MonthlyPrice).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.AnnualPrice).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.MaxBranches).GreaterThan(0);
        RuleFor(x => x.MaxUsers).GreaterThan(0);
        RuleFor(x => x.MaxMonthlyShipments).GreaterThan(0);
    }
}
