using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShipFlow.Domain.Constants;
using ShipFlow.Domain.Entities.Platform;
using ShipFlow.Domain.Entities.Security;
using ShipFlow.Domain.Enums;
using ShipFlow.Infrastructure.Identity;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Persistence;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ShipFlowDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        var existingCodes = await dbContext.Permissions
            .Select(p => p.Code)
            .ToListAsync(cancellationToken);
        var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);

        foreach (var (code, module, description) in SystemPermissions.All)
        {
            if (!existingSet.Contains(code))
            {
                dbContext.Permissions.Add(new Permission
                {
                    Code = code,
                    Module = module,
                    Description = description
                });
            }
        }

        var existingPlanCodes = await dbContext.SubscriptionPlans
            .Select(p => p.Code)
            .ToListAsync(cancellationToken);
        var planSet = new HashSet<string>(existingPlanCodes, StringComparer.OrdinalIgnoreCase);

        if (!planSet.Contains("STARTER"))
        {
            dbContext.SubscriptionPlans.Add(new SubscriptionPlan
            {
                Code = "STARTER",
                Name = "Starter",
                MonthlyPrice = 49.00m,
                AnnualPrice = 490.00m,
                MaxBranches = 2,
                MaxUsers = 15,
                MaxMonthlyShipments = 1000,
                IsActive = true
            });
        }

        if (!planSet.Contains("GROWTH"))
        {
            dbContext.SubscriptionPlans.Add(new SubscriptionPlan
            {
                Code = "GROWTH",
                Name = "Growth",
                MonthlyPrice = 149.00m,
                AnnualPrice = 1490.00m,
                MaxBranches = 10,
                MaxUsers = 75,
                MaxMonthlyShipments = 10000,
                IsActive = true
            });
        }

        if (!planSet.Contains("ENTERPRISE"))
        {
            dbContext.SubscriptionPlans.Add(new SubscriptionPlan
            {
                Code = "ENTERPRISE",
                Name = "Enterprise",
                MonthlyPrice = 499.00m,
                AnnualPrice = 4990.00m,
                MaxBranches = 100,
                MaxUsers = 500,
                MaxMonthlyShipments = 100000,
                IsActive = true
            });
        }

        var superAdminNormalized = SystemRoleTemplates.SuperAdmin.ToUpperInvariant();
        var superAdminRole = await dbContext.Roles
            .FirstOrDefaultAsync(r => r.CompanyId == null && r.NormalizedName == superAdminNormalized, cancellationToken);

        if (superAdminRole is null)
        {
            superAdminRole = new ApplicationRole
            {
                Id = Guid.CreateVersion7(),
                CompanyId = null,
                Name = SystemRoleTemplates.SuperAdmin,
                NormalizedName = superAdminNormalized,
                Description = "ShipFlow SaaS Platform Administrator",
                IsSystemRole = true
            };
            dbContext.Roles.Add(superAdminRole);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var superAdminEmail = configuration["Seed:SuperAdminEmail"];
        var superAdminPassword = configuration["Seed:SuperAdminPassword"];
        if (!string.IsNullOrWhiteSpace(superAdminEmail) && !string.IsNullOrWhiteSpace(superAdminPassword))
        {
            var existingAdmin = await userManager.FindByEmailAsync(superAdminEmail);
            if (existingAdmin is null)
            {
                var admin = new ApplicationUser
                {
                    UserName = superAdminEmail.Trim(),
                    Email = superAdminEmail.Trim(),
                    CompanyId = null,
                    UserType = UserType.SUPER_ADMIN,
                    FullName = "ShipFlow Platform Administrator",
                    HasAllBranchAccess = true,
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow,
                    EmailConfirmed = true
                };

                var created = await userManager.CreateAsync(admin, superAdminPassword);
                if (created.Succeeded)
                {
                    dbContext.UserRoles.Add(new IdentityUserRole<Guid>
                    {
                        UserId = admin.Id,
                        RoleId = superAdminRole.Id
                    });
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
            }
        }

        await SeedDemoTenantIfEnabledAsync(dbContext, userManager, configuration, cancellationToken);
    }

    private static async Task SeedDemoTenantIfEnabledAsync(
        ShipFlowDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(configuration["Seed:EnableDemoData"], "true", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var demoEmail = configuration["Seed:DemoAdminEmail"];
        var demoPassword = configuration["Seed:DemoAdminPassword"];
        if (string.IsNullOrWhiteSpace(demoEmail) || string.IsNullOrWhiteSpace(demoPassword))
        {
            return;
        }

        if (await dbContext.Companies.AnyAsync(c => c.CompanyCode == "DEMO-APEX", cancellationToken))
        {
            return;
        }

        var growthPlan = await dbContext.SubscriptionPlans.FirstOrDefaultAsync(p => p.Code == "GROWTH", cancellationToken);
        if (growthPlan is null)
        {
            return;
        }

        var company = new Company
        {
            CompanyCode = "DEMO-APEX",
            LegalName = "Apex Courier Demo Pvt Ltd",
            DisplayName = "Apex Courier Demo",
            AwbPrefix = "APX",
            ContactEmail = demoEmail.Trim(),
            ContactPhone = "+15550199",
            Country = "US",
            CurrencyCode = "USD",
            Status = CompanyStatus.ACTIVE
        };
        dbContext.Companies.Add(company);
        dbContext.CompanySettings.Add(new CompanySetting { CompanyId = company.Id });
        dbContext.CompanySubscriptions.Add(new CompanySubscription
        {
            CompanyId = company.Id,
            PlanId = growthPlan.Id,
            BillingCycle = BillingCycle.MONTHLY,
            Status = SubscriptionStatus.ACTIVE,
            StartDateUtc = DateTime.UtcNow,
            EndDateUtc = DateTime.UtcNow.AddMonths(1),
            NextBillingAmount = growthPlan.MonthlyPrice
        });

        var originBranch = new ShipFlow.Domain.Entities.Organization.Branch
        {
            CompanyId = company.Id,
            BranchCode = "HQ01",
            Name = "Apex Central Hub",
            BranchType = BranchType.HUB,
            AddressLine = "100 Logistics Pkwy",
            City = "Chicago",
            State = "IL",
            PostalCode = "60601",
            ZoneCode = "DEFAULT",
            TimeZoneId = "America/Chicago",
            IsActive = true
        };
        var destBranch = new ShipFlow.Domain.Entities.Organization.Branch
        {
            CompanyId = company.Id,
            BranchCode = "NYC01",
            Name = "Newark Gateway",
            BranchType = BranchType.DESTINATION,
            AddressLine = "200 Port Blvd",
            City = "Newark",
            State = "NJ",
            PostalCode = "07102",
            ZoneCode = "DEFAULT",
            TimeZoneId = "America/New_York",
            IsActive = true
        };
        dbContext.Branches.AddRange(originBranch, destBranch);

        var adminRole = new ApplicationRole
        {
            Id = Guid.CreateVersion7(),
            CompanyId = company.Id,
            Name = SystemRoleTemplates.CompanyOwner,
            NormalizedName = $"{company.CompanyCode}:{SystemRoleTemplates.CompanyOwner}".ToUpperInvariant(),
            Description = "Demo Tenant Owner",
            IsSystemRole = true
        };
        dbContext.Roles.Add(adminRole);

        var allPermissions = await dbContext.Permissions.ToListAsync(cancellationToken);
        foreach (var perm in allPermissions)
        {
            dbContext.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = perm.Id });
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var demoAdmin = new ApplicationUser
        {
            UserName = demoEmail.Trim(),
            Email = demoEmail.Trim(),
            CompanyId = company.Id,
            UserType = UserType.TENANT_STAFF,
            FullName = "Apex Demo Operations Director",
            HasAllBranchAccess = true,
            IsActive = true,
            EmailConfirmed = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        if ((await userManager.CreateAsync(demoAdmin, demoPassword)).Succeeded)
        {
            dbContext.UserRoles.Add(new IdentityUserRole<Guid> { UserId = demoAdmin.Id, RoleId = adminRole.Id });
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
