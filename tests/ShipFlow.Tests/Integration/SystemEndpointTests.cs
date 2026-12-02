using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipFlow.Infrastructure.Persistence;
using ShipFlow.Infrastructure.Persistence.Interceptors;

namespace ShipFlow.Tests.Integration;

public sealed class SystemEndpointTests : IClassFixture<SystemEndpointTests.ShipFlowTestFactory>
{
    private readonly HttpClient _client;

    public SystemEndpointTests(ShipFlowTestFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Ping_ShouldReturnOkWithCorrelationHeader()
    {
        var response = await _client.GetAsync("/api/v1/system/ping");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Contains("X-Correlation-Id").Should().BeTrue();

        var payload = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(payload);
        json.RootElement.GetProperty("service").GetString().Should().Be("ShipFlow.Api");
        json.RootElement.GetProperty("version").GetString().Should().Be("v1");
    }

    [Fact]
    public async Task Health_ShouldReturnHealthyWhenDatabaseIsReachable()
    {
        var response = await _client.GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    public sealed class ShipFlowTestFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            _connection.Open();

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
}
