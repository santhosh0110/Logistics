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
    }
}
