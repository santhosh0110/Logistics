using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ShipFlow.Application.Billing;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Customers;
using ShipFlow.Application.Delivery;
using ShipFlow.Application.Dispatch;
using ShipFlow.Application.Global;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Pickup;
using ShipFlow.Application.Platform;
using ShipFlow.Application.Rating;
using ShipFlow.Application.ReportingAndSync;
using ShipFlow.Application.Security;
using ShipFlow.Application.Shipments;
using ShipFlow.Application.Warehouse;
using ShipFlow.Domain.StateMachine;
using ShipFlow.Infrastructure.Billing;
using ShipFlow.Infrastructure.Customers;
using ShipFlow.Infrastructure.Delivery;
using ShipFlow.Infrastructure.Dispatch;
using ShipFlow.Infrastructure.Global;
using ShipFlow.Infrastructure.Identity;
using ShipFlow.Infrastructure.Organization;
using ShipFlow.Infrastructure.Persistence;
using ShipFlow.Infrastructure.Persistence.Interceptors;
using ShipFlow.Infrastructure.Pickup;
using ShipFlow.Infrastructure.Platform;
using ShipFlow.Infrastructure.Rating;
using ShipFlow.Infrastructure.ReportingAndSync;
using ShipFlow.Infrastructure.Security;
using ShipFlow.Infrastructure.Services;
using ShipFlow.Infrastructure.Shipments;
using ShipFlow.Infrastructure.Warehouse;

namespace ShipFlow.Infrastructure;

public static class DependencyInjection
{
    private const string DevFallbackSigningKey = "ShipFlow-LocalDev-JWT-Key-Must-Be-Replaced-In-Prod-2026!";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment? environment = null)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddScoped<ICurrentTenantService, CurrentTenantService>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<TenantSaveChangesInterceptor>();

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

        services.AddDbContext<ShipFlowDbContext>((sp, options) =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.MigrationsAssembly(typeof(ShipFlowDbContext).Assembly.FullName);
                sqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
            });
            options.AddInterceptors(sp.GetRequiredService<TenantSaveChangesInterceptor>());
        });

        services.AddDataProtection();

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.User.RequireUniqueEmail = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<ShipFlowDbContext>()
            .AddDefaultTokenProviders();

        var jwtOptions = new JwtOptions();
        configuration.GetSection(JwtOptions.SectionName).Bind(jwtOptions);
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        var signingKey = jwtOptions.SigningKey;
        if (string.IsNullOrWhiteSpace(signingKey))
        {
            if (environment is not null && environment.IsProduction())
            {
                throw new InvalidOperationException("Jwt:SigningKey must be configured in Production.");
            }

            signingKey = DevFallbackSigningKey;
        }

        if (Encoding.UTF8.GetByteCount(signingKey) < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes.");
        }

        services.AddSingleton<IJwtTokenGenerator>(sp =>
            new JwtTokenGenerator(sp.GetRequiredService<IOptions<JwtOptions>>(), signingKey));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = ClaimTypes.NameIdentifier,
                    RoleClaimType = ClaimTypes.Role
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IBranchAccessValidator, BranchAccessValidator>();
        services.AddScoped<ISubscriptionGuard, SubscriptionGuard>();
        services.AddScoped<IPlatformService, PlatformService>();
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IRoleManagementService, RoleManagementService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IRateService, RateService>();
        services.AddScoped<IAwbGenerator, AwbGenerator>();
        services.AddSingleton<IBarcodeGenerator, LocalSvgBarcodeGenerator>();
        services.AddSingleton<IShipmentStateMachine, ShipmentStateMachine>();
        services.AddScoped<IShipmentService, ShipmentService>();
        services.AddScoped<IPickupService, PickupService>();
        services.AddScoped<IWarehouseService, WarehouseService>();
        services.AddScoped<IBaggingService, BaggingService>();
        services.AddScoped<IFleetService, FleetService>();
        services.AddScoped<IManifestService, ManifestService>();
        services.AddScoped<ITransitService, TransitService>();
        services.AddScoped<IDeliveryService, DeliveryService>();
        services.AddSingleton<IFileStorage>(_ => new LocalFileStorage());
        services.AddScoped<ISmsSender, LoggingSmsSender>();
        services.AddScoped<IEmailSender, LoggingEmailSender>();
        services.AddSingleton<IPaymentGateway, MockSignedPaymentGateway>();
        services.AddSingleton<IPdfGenerator, LocalHtmlPdfGenerator>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<IPaymentAndCodService, PaymentAndCodService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<INotificationAndSupportService, NotificationAndSupportService>();
        services.AddScoped<IMobileSyncService, MobileSyncService>();
        services.AddHttpClient("Webhooks");
        services.AddScoped<IFxRateService, GlobalPlatformService>();
        services.AddScoped<IBrandingService, GlobalPlatformService>();
        services.AddScoped<IWebhookService, GlobalPlatformService>();
        services.AddScoped<IApiKeyService, GlobalPlatformService>();
        services.AddScoped<IGdprService, GlobalPlatformService>();
        services.TryAddScoped<IRealtimeNotifier, NullRealtimeNotifier>();

        return services;
    }
}
