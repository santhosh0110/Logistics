using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ShipFlow.Application.Customers;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Rating;
using ShipFlow.Application.Security;
using ShipFlow.Application.Shipments;

namespace ShipFlow.Tests.Integration;

public sealed class BookingRatingAndTrackingTests : IClassFixture<ShipFlowWebApplicationFactory>
{
    private readonly ShipFlowWebApplicationFactory _factory;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public BookingRatingAndTrackingTests(ShipFlowWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Booking_Idempotency_CreditLimit_Cancel_And_PrivacySafePublicTracking_ShouldWorkEndToEnd()
    {
        var anonClient = _factory.CreateClient();
        var superToken = await LoginAsync(
            anonClient,
            ShipFlowWebApplicationFactory.SuperAdminEmail,
            ShipFlowWebApplicationFactory.SuperAdminPassword,
            "SuperAdmin");
        var superClient = CreateAuthorizedClient(superToken.AccessToken);

        // Setup active company
        var ownerEmail = $"owner-{Guid.NewGuid():N}@swift.example";
        var prefix = $"SW{Random.Shared.Next(10, 99)}";
        var regRes = await anonClient.PostAsJsonAsync("/api/v1/auth/register-company", new RegisterCompanyRequest(
            "Swift Cargo Inc",
            "Swift Cargo",
            prefix,
            ownerEmail,
            "+15550999",
            "US",
            "USD",
            null,
            "GROWTH",
            "MONTHLY",
            "Swift Owner",
            "Owner#2026!",
            "Origin Hub",
            "ORG01",
            "New York",
            "NY",
            "10001"));
        regRes.EnsureSuccessStatusCode();
        var companyId = (await regRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("companyId").GetGuid();
        (await superClient.PostAsync($"/api/v1/platform/companies/{companyId}/approve", null)).EnsureSuccessStatusCode();

        var ownerSession = await LoginAsync(anonClient, ownerEmail, "Owner#2026!", "Admin");
        var ownerClient = CreateAuthorizedClient(ownerSession.AccessToken);

        // Configure 10% tax in Company Settings
        (await ownerClient.PutAsJsonAsync("/api/v1/companies/settings", new UpdateCompanySettingRequest(
            5000m, "Sales Tax", 10m, 3, false, true, false, true, true))).EnsureSuccessStatusCode();

        var branches = (await ownerClient.GetFromJsonAsync<List<BranchDto>>("/api/v1/branches", JsonOptions))!;
        var originBranch = branches[0];

        var destBranchRes = await ownerClient.PostAsJsonAsync("/api/v1/branches", new CreateBranchRequest(
            "DST01", "Chicago Hub", "DESTINATION", "500 W Madison", "Chicago", "IL", "60661", "MIDWEST", "America/Chicago"));
        destBranchRes.EnsureSuccessStatusCode();
        var destBranch = (await destBranchRes.Content.ReadFromJsonAsync<BranchDto>(JsonOptions))!;

        // Create ServiceType & RateCard
        var serviceRes = await ownerClient.PostAsJsonAsync("/api/v1/rates/service-types",
            new CreateServiceTypeRequest("EXP", "Express Air", null, 1, 2));
        serviceRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var service = (await serviceRes.Content.ReadFromJsonAsync<ServiceTypeDto>(JsonOptions))!;

        var rateRes = await ownerClient.PostAsJsonAsync("/api/v1/rates/rate-cards", new CreateRateCardRequest(
            service.Id,
            "DEFAULT",
            "MIDWEST",
            10m,
            5m,
            2m,
            3m,
            null,
            [new RateSlabInput(0m, 100m, 30m, 2m)]));
        rateRes.StatusCode.Should().Be(HttpStatusCode.Created);

        // Create B2B customer with $100 credit limit
        var custRes = await ownerClient.PostAsJsonAsync("/api/v1/customers", new CreateCustomerRequest(
            "B2B-001", "Acme Retail", "billing@acme.example", "+15551111", "B2B", "GST-99", true, 100m));
        custRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var customer = (await custRes.Content.ReadFromJsonAsync<CustomerDto>(JsonOptions))!;

        // Rate Estimate check (TEST-SHIP-001)
        var estRes = await ownerClient.PostAsJsonAsync("/api/v1/rates/estimate", new RateEstimateRequest(
            originBranch.Id,
            destBranch.Id,
            service.Id,
            "CREDIT_ACCOUNT",
            0m,
            [new EstimatePackageInput("Electronics Box", 1, 4m, 50m, 40m, 20m)]));
        estRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var est = (await estRes.Content.ReadFromJsonAsync<RateEstimateResponse>(JsonOptions))!;
        est.ChargeableWeightKg.Should().Be(8.000m);
        est.GrandTotal.Should().BeGreaterThan(0m);

        // Book Shipment with Idempotency-Key (TEST-SHIP-001 & TEST-SHIP-003)
        var idemKey = Guid.NewGuid();
        var bookRequest = new BookShipmentRequest(
            customer.Id,
            originBranch.Id,
            destBranch.Id,
            service.Id,
            "Alice Sender",
            "+15552222",
            new AddressPayload("123 Main St", null, "New York", "NY", "10001", "US"),
            "Bob Receiver",
            "+15553333",
            new AddressPayload("999 Lake Shore Dr", "Apt 4B", "Chicago", "IL", "60611", "US"),
            "CREDIT_ACCOUNT",
            0m,
            [new EstimatePackageInput("Electronics Box", 1, 4m, 50m, 40m, 20m)]);

        using var msg1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/shipments")
        {
            Content = JsonContent.Create(bookRequest)
        };
        msg1.Headers.Add("Idempotency-Key", idemKey.ToString());
        var bookRes1 = await ownerClient.SendAsync(msg1);
        bookRes1.StatusCode.Should().Be(HttpStatusCode.Created);
        var shipment1 = (await bookRes1.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;
        shipment1.AwbNumber.Should().StartWith(prefix);
        shipment1.CurrentStatus.Should().Be("BOOKED");
        shipment1.ChargeableWeightKg.Should().Be(8.000m);

        // Retry with same Idempotency-Key returns same AWB without creating duplicate
        using var msg2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/shipments")
        {
            Content = JsonContent.Create(bookRequest)
        };
        msg2.Headers.Add("Idempotency-Key", idemKey.ToString());
        var bookRes2 = await ownerClient.SendAsync(msg2);
        var shipment2 = (await bookRes2.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;
        shipment2.Id.Should().Be(shipment1.Id);
        shipment2.AwbNumber.Should().Be(shipment1.AwbNumber);

        // Second credit booking exceeds remaining $100 credit limit -> 403 CREDIT_LIMIT_EXCEEDED
        var secondBook = await ownerClient.PostAsJsonAsync("/api/v1/shipments", bookRequest);
        secondBook.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Label SVG endpoint
        var labelRes = await ownerClient.GetAsync($"/api/v1/shipments/{shipment1.Id}/label");
        labelRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var label = (await labelRes.Content.ReadFromJsonAsync<ShipmentLabelDto>(JsonOptions))!;
        label.AwbNumber.Should().Be(shipment1.AwbNumber);
        label.BarcodeSvgBase64.Should().NotBeNullOrWhiteSpace();

        // BR-TEN-006: Anonymous Public Tracking returns sanitized milestones ONLY (zero PII/amounts)
        var publicRes = await anonClient.GetAsync($"/api/v1/tracking/public/{shipment1.AwbNumber}");
        publicRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var rawPublicJson = await publicRes.Content.ReadAsStringAsync();
        rawPublicJson.Should().NotContain("Alice Sender");
        rawPublicJson.Should().NotContain("Bob Receiver");
        rawPublicJson.Should().NotContain("+15552222");
        rawPublicJson.Should().NotContain("+15553333");
        rawPublicJson.Should().NotContain("123 Main St");
        rawPublicJson.Should().NotContain("999 Lake Shore Dr");
        rawPublicJson.Should().NotContain("totalAmount");

        var publicDto = JsonSerializer.Deserialize<PublicTrackingDto>(rawPublicJson, JsonOptions)!;
        publicDto.OriginCity.Should().Be("New York");
        publicDto.DestinationCity.Should().Be("Chicago");
        publicDto.Timeline.Should().HaveCount(1);

        // Cancel booked shipment via centralized state machine
        var cancelRes = await ownerClient.PostAsJsonAsync($"/api/v1/shipments/{shipment1.Id}/cancel",
            new ShipmentReasonRequest("Sender requested cancellation"));
        cancelRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var cancelled = (await cancelRes.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;
        cancelled.CurrentStatus.Should().Be("CANCELLED");
        cancelled.Trackings.Should().HaveCount(2);
    }

    private async Task<AuthTokenResponse> LoginAsync(HttpClient client, string email, string password, string scope)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password, scope));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await res.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions))!;
    }

    private HttpClient CreateAuthorizedClient(string jwt)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        return client;
    }
}
