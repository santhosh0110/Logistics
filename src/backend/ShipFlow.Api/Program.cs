using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Serilog;
using ShipFlow.Api.Authorization;
using ShipFlow.Api.Filters;
using ShipFlow.Api.Hubs;
using ShipFlow.Api.Middleware;
using ShipFlow.Application;
using ShipFlow.Application.ReportingAndSync;
using ShipFlow.Infrastructure;
using ShipFlow.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/shipflow-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/shipflow-.log", rollingInterval: RollingInterval.Day));

builder.Services.AddApplication();
builder.Services.AddScoped<IRealtimeNotifier, SignalRRealtimeNotifier>();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddSignalR();

builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("SuperAdminOnly", policy =>
        policy.RequireAuthenticatedUser()
            .RequireClaim("portal_scope", "SuperAdmin")
            .RequireClaim("user_type", "SUPER_ADMIN"));

    options.AddPolicy("TenantAuthenticated", policy =>
        policy.RequireAuthenticatedUser()
            .RequireAssertion(ctx =>
                !string.Equals(ctx.User.FindFirst("portal_scope")?.Value, "SuperAdmin", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(ctx.User.FindFirst("company_id")?.Value)));
});

builder.Services
    .AddControllers(options =>
    {
        options.Filters.Add<FluentValidationActionFilter>();
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ShipFlow Logistics API",
        Version = "v1",
        Description = "Multi-tenant Logistics & Shipment Management SaaS API"
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT Bearer token"
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("ShipFlowWebClients", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173", "http://localhost:5174", "http://localhost:5175"];
        policy.WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddHealthChecks()
    .AddDbContextCheck<ShipFlowDbContext>("sqlserver");

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "ShipFlow API v1");
    });
}

app.UseCors("ShipFlowWebClients");
app.UseAuthentication();
app.UseMiddleware<ApiKeyAuthMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapHub<LogisticsHub>("/hubs/logistics");
app.MapHealthChecks("/health");

if (!Microsoft.EntityFrameworkCore.EF.IsDesignTime)
{
    await DbInitializer.SeedAsync(app.Services);
}

app.Run();

public partial class Program;
