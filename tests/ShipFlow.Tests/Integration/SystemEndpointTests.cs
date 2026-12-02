using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace ShipFlow.Tests.Integration;

public sealed class SystemEndpointTests : IClassFixture<ShipFlowWebApplicationFactory>
{
    private readonly HttpClient _client;

    public SystemEndpointTests(ShipFlowWebApplicationFactory factory)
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
}
