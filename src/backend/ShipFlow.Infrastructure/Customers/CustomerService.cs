using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Common.Models;
using ShipFlow.Application.Customers;
using ShipFlow.Application.Security;
using ShipFlow.Domain.Entities.Customers;
using ShipFlow.Domain.Enums;
using ShipFlow.Domain.Exceptions;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Customers;

public sealed class CustomerService : ICustomerService
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly ICurrentTenantService _currentTenantService;
    private readonly ICurrentUserService _currentUserService;
    private readonly ISubscriptionGuard _subscriptionGuard;

    public CustomerService(
        ShipFlowDbContext dbContext,
        ICurrentTenantService currentTenantService,
        ICurrentUserService currentUserService,
        ISubscriptionGuard subscriptionGuard)
    {
        _dbContext = dbContext;
        _currentTenantService = currentTenantService;
        _currentUserService = currentUserService;
        _subscriptionGuard = subscriptionGuard;
    }

    private Guid RequireCompanyId() =>
        _currentTenantService.CompanyId
        ?? throw new ForbiddenDomainException("Tenant context is required.", "TENANT_CONTEXT_REQUIRED");

    public async Task<PagedResult<CustomerDto>> GetCustomersAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Customers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => c.Name.Contains(term) || c.Email.Contains(term) || c.CustomerCode.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(c => c.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => MapCustomer(c))
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomerDto>(items, page, pageSize, total);
    }

    public async Task<CustomerDto> GetCustomerByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireCompanyId();
        var customer = await _dbContext.Customers.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException($"Customer '{id}' was not found.");

        return MapCustomer(customer);
    }

    public async Task<CustomerDto> CreateCustomerAsync(
        CreateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var code = request.CustomerCode.Trim().ToUpperInvariant();
        if (await _dbContext.Customers.AnyAsync(c => c.CustomerCode == code, cancellationToken))
        {
            throw new ConflictDomainException($"Customer code '{code}' already exists.", "CUSTOMER_CODE_EXISTS");
        }

        var customer = new Customer
        {
            CompanyId = companyId,
            CustomerCode = code,
            Name = request.Name.Trim(),
            Email = request.Email.Trim(),
            Phone = request.Phone.Trim(),
            CustomerType = Enum.Parse<CustomerType>(request.CustomerType, ignoreCase: true),
            TaxId = request.TaxId?.Trim(),
            IsCreditApproved = request.IsCreditApproved,
            CreditLimit = decimal.Round(request.CreditLimit, 2, MidpointRounding.AwayFromZero),
            CurrentBalance = 0m,
            IsActive = true
        };

        _dbContext.Customers.Add(customer);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapCustomer(customer);
    }

    public async Task<CustomerDto> UpdateCustomerAsync(
        Guid id,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);

        var customer = await _dbContext.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundDomainException($"Customer '{id}' was not found.");

        customer.Name = request.Name.Trim();
        customer.Email = request.Email.Trim();
        customer.Phone = request.Phone.Trim();
        customer.CustomerType = Enum.Parse<CustomerType>(request.CustomerType, ignoreCase: true);
        customer.TaxId = request.TaxId?.Trim();
        customer.IsCreditApproved = request.IsCreditApproved;
        customer.CreditLimit = decimal.Round(request.CreditLimit, 2, MidpointRounding.AwayFromZero);
        customer.IsActive = request.IsActive;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapCustomer(customer);
    }

    public async Task<IReadOnlyList<CustomerAddressDto>> GetMyAddressesAsync(CancellationToken cancellationToken = default)
    {
        var customer = await ResolveCurrentCustomerAsync(cancellationToken);
        return await _dbContext.CustomerAddresses
            .AsNoTracking()
            .Where(a => a.CustomerId == customer.Id)
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.Label)
            .Select(a => MapAddress(a))
            .ToListAsync(cancellationToken);
    }

    public async Task<CustomerAddressDto> CreateMyAddressAsync(
        CreateCustomerAddressRequest request,
        CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        var customer = await ResolveCurrentCustomerAsync(cancellationToken);

        if (request.IsDefault)
        {
            var existingDefaults = await _dbContext.CustomerAddresses
                .Where(a => a.CustomerId == customer.Id && a.IsDefault)
                .ToListAsync(cancellationToken);
            foreach (var item in existingDefaults)
            {
                item.IsDefault = false;
            }
        }

        var address = new CustomerAddress
        {
            CompanyId = companyId,
            CustomerId = customer.Id,
            Label = request.Label.Trim(),
            ContactName = request.ContactName.Trim(),
            ContactPhone = request.ContactPhone.Trim(),
            AddressLine1 = request.AddressLine1.Trim(),
            AddressLine2 = request.AddressLine2?.Trim(),
            City = request.City.Trim(),
            State = request.State.Trim(),
            PostalCode = request.PostalCode.Trim(),
            Country = request.Country.Trim(),
            IsDefault = request.IsDefault
        };

        _dbContext.CustomerAddresses.Add(address);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapAddress(address);
    }

    public async Task DeleteMyAddressAsync(Guid addressId, CancellationToken cancellationToken = default)
    {
        var companyId = RequireCompanyId();
        await _subscriptionGuard.EnsureOperationalWriteAllowedAsync(companyId, cancellationToken: cancellationToken);
        var customer = await ResolveCurrentCustomerAsync(cancellationToken);

        var address = await _dbContext.CustomerAddresses
            .FirstOrDefaultAsync(a => a.Id == addressId && a.CustomerId == customer.Id, cancellationToken)
            ?? throw new NotFoundDomainException($"Address '{addressId}' was not found.");

        _dbContext.CustomerAddresses.Remove(address);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<Customer> ResolveCurrentCustomerAsync(CancellationToken cancellationToken)
    {
        RequireCompanyId();
        var userId = _currentUserService.UserId
            ?? throw new UnauthorizedDomainException("User is not authenticated.");

        return await _dbContext.Customers
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken)
            ?? throw new NotFoundDomainException("Customer profile not found for current user.");
    }

    private static CustomerDto MapCustomer(Customer c) => new(
        c.Id, c.UserId, c.CustomerCode, c.Name, c.Email, c.Phone,
        c.CustomerType.ToString(), c.TaxId, c.IsCreditApproved,
        c.CreditLimit, c.CurrentBalance, c.IsActive);

    private static CustomerAddressDto MapAddress(CustomerAddress a) => new(
        a.Id, a.Label, a.ContactName, a.ContactPhone, a.AddressLine1, a.AddressLine2,
        a.City, a.State, a.PostalCode, a.Country, a.IsDefault);
}
