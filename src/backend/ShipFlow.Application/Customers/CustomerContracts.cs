using FluentValidation;
using ShipFlow.Application.Common.Models;

namespace ShipFlow.Application.Customers;

public sealed record CustomerDto(
    Guid Id,
    Guid? UserId,
    string CustomerCode,
    string Name,
    string Email,
    string Phone,
    string CustomerType,
    string? TaxId,
    bool IsCreditApproved,
    decimal CreditLimit,
    decimal CurrentBalance,
    bool IsActive);

public sealed record CreateCustomerRequest(
    string CustomerCode,
    string Name,
    string Email,
    string Phone,
    string CustomerType,
    string? TaxId,
    bool IsCreditApproved,
    decimal CreditLimit);

public sealed record UpdateCustomerRequest(
    string Name,
    string Email,
    string Phone,
    string CustomerType,
    string? TaxId,
    bool IsCreditApproved,
    decimal CreditLimit,
    bool IsActive);

public sealed record CustomerAddressDto(
    Guid Id,
    string Label,
    string ContactName,
    string ContactPhone,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string State,
    string PostalCode,
    string Country,
    bool IsDefault);

public sealed record CreateCustomerAddressRequest(
    string Label,
    string ContactName,
    string ContactPhone,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string State,
    string PostalCode,
    string Country,
    bool IsDefault);

public interface ICustomerService
{
    Task<PagedResult<CustomerDto>> GetCustomersAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<CustomerDto> GetCustomerByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CustomerDto> CreateCustomerAsync(CreateCustomerRequest request, CancellationToken cancellationToken = default);
    Task<CustomerDto> UpdateCustomerAsync(Guid id, UpdateCustomerRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CustomerAddressDto>> GetMyAddressesAsync(CancellationToken cancellationToken = default);
    Task<CustomerAddressDto> CreateMyAddressAsync(CreateCustomerAddressRequest request, CancellationToken cancellationToken = default);
    Task DeleteMyAddressAsync(Guid addressId, CancellationToken cancellationToken = default);
}

public sealed class CreateCustomerRequestValidator : AbstractValidator<CreateCustomerRequest>
{
    public CreateCustomerRequestValidator()
    {
        RuleFor(x => x.CustomerCode).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(50);
        RuleFor(x => x.CustomerType).Must(t => t is "RETAIL" or "B2B");
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0m);
    }
}

public sealed class CreateCustomerAddressRequestValidator : AbstractValidator<CreateCustomerAddressRequest>
{
    public CreateCustomerAddressRequestValidator()
    {
        RuleFor(x => x.Label).NotEmpty().MaximumLength(60);
        RuleFor(x => x.ContactName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.ContactPhone).NotEmpty().MaximumLength(50);
        RuleFor(x => x.AddressLine1).NotEmpty().MaximumLength(300);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.State).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PostalCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
    }
}
