using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipFlow.Infrastructure.Persistence;
using ShipFlow.Infrastructure.Persistence.Interceptors;

namespace ShipFlow.Tests.Integration;

public sealed class ShipFlowWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public const string SuperAdminEmail = "superadmin@shipflow.io";
    public const string SuperAdminPassword = "SuperAdmin#2026!";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:SuperAdminEmail"] = SuperAdminEmail,
                ["Seed:SuperAdminPassword"] = SuperAdminPassword,
                ["Jwt:SigningKey"] = "ShipFlow-Integration-Test-Signing-Key-2026-Secure!"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<ShipFlowDbContext>>();
            services.RemoveAll<DbContextOptions<ShipFlowDbContext>>();
            services.RemoveAll<ShipFlowDbContext>();

            services.AddDbContext<ShipFlowDbContext>((sp, options) =>
            {
                options.UseSqlite(_connection);
                options.AddInterceptors(sp.GetRequiredService<TenantSaveChangesInterceptor>());
            });

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ShipFlowDbContext>();
            db.Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
