using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ShipFlow.Application.Customers;
using ShipFlow.Application.Global;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Rating;
using ShipFlow.Application.Security;
using ShipFlow.Application.Shipments;

namespace ShipFlow.Tests.Integration;

public sealed class GlobalV2EnterpriseTests : IClassFixture<ShipFlowWebApplicationFactory>
{
    private readonly ShipFlowWebApplicationFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public GlobalV2EnterpriseTests(ShipFlowWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GlobalV2_FxRates_InternationalCustoms_ThermalLabel_CommercialInvoice_Branding_ApiKey_And_Gdpr_ShouldSucceed()
    {
        var anonClient = _factory.CreateClient();
        var superToken = await LoginAsync(
            anonClient,
            ShipFlowWebApplicationFactory.SuperAdminEmail,
            ShipFlowWebApplicationFactory.SuperAdminPassword,
            "SuperAdmin");
        var superClient = CreateAuthorizedClient(superToken.AccessToken);

        var ownerEmail = $"owner-{Guid.NewGuid():N}@globalv2.example";
        var prefix = $"GL{Random.Shared.Next(10, 99)}";
        var regRes = await anonClient.PostAsJsonAsync("/api/v1/auth/register-company", new RegisterCompanyRequest(
            "GlobalExpress Logistics", "GlobalExpress", prefix, ownerEmail, "+15559900", "US", "USD",
            "US-EIN-99", "GROWTH", "MONTHLY", "Global Owner", "Owner#2026!",
            "New York Gateway", "NYC01", "New York", "NY", "10001"));
        regRes.EnsureSuccessStatusCode();
        var companyId = (await regRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("companyId").GetGuid();
        (await superClient.PostAsync($"/api/v1/platform/companies/{companyId}/approve", null)).EnsureSuccessStatusCode();

        var ownerSession = await LoginAsync(anonClient, ownerEmail, "Owner#2026!", "Admin");
        var ownerClient = CreateAuthorizedClient(ownerSession.AccessToken);
        var originBranch = (await ownerClient.GetFromJsonAsync<List<BranchDto>>("/api/v1/branches", JsonOptions))![0];

        // 1. Create international destination branch (DE)
        var deRes = await ownerClient.PostAsJsonAsync("/api/v1/branches", new CreateBranchRequest(
            "FRA01", "Frankfurt Hub", "DESTINATION", "Cargo City 5", "Frankfurt", "HE", "60549", "DEFAULT", "Europe/Berlin", "DE"));
        deRes.EnsureSuccessStatusCode();
        var destBranch = (await deRes.Content.ReadFromJsonAsync<BranchDto>(JsonOptions))!;
        destBranch.CountryCode.Should().Be("DE");

        // 2. White-label branding & global defaults + FX rate USD -> EUR
        var brandingRes = await ownerClient.PutAsJsonAsync("/api/v1/companies/branding", new UpdateCompanyBrandingRequest(
            "#0F766E", "#14B8A6", "https://cdn.globalexpress.example/logo.svg", "track.globalexpress.example",
            "de", "METRIC", "Europe/Berlin", 5.0m));
        brandingRes.EnsureSuccessStatusCode();

        var fxRes = await ownerClient.PostAsJsonAsync("/api/v1/fx-rates", new UpsertExchangeRateRequest("EUR", 0.92m, true));
        fxRes.EnsureSuccessStatusCode();
        var fxConv = await ownerClient.GetFromJsonAsync<ConvertCurrencyResponse>("/api/v1/fx-rates/convert?amount=100&targetCurrency=EUR", JsonOptions);
        fxConv!.ConvertedAmount.Should().Be(92.00m);

        // 3. Configure Rate Card + Customer
        var service = (await (await ownerClient.PostAsJsonAsync("/api/v1/rates/service-types",
            new CreateServiceTypeRequest("AIR", "International Air Priority", null, 1, 3))).Content.ReadFromJsonAsync<ServiceTypeDto>(JsonOptions))!;
        (await ownerClient.PostAsJsonAsync("/api/v1/rates/rate-cards", new CreateRateCardRequest(
            service.Id, "DEFAULT", "DEFAULT", 0m, 0m, 2m, 2m, null,
            [new RateSlabInput(0m, 100m, 100m, 5m)]))).EnsureSuccessStatusCode();

        var cust = (await (await ownerClient.PostAsJsonAsync("/api/v1/customers", new CreateCustomerRequest(
            "B2B-DE", "Berlin Imports GmbH", "imports@berlin.example", "+4930123456", "B2B", "DE-VAT-1", true, 10000m))).Content.ReadFromJsonAsync<CustomerDto>(JsonOptions))!;

        // 4. Create Enterprise API Key & book international shipment using X-Api-Key only (no Bearer token)
        var apiKeyRes = await ownerClient.PostAsJsonAsync("/api/v1/api-keys", new CreateApiKeyRequest(
            "ERP Connector", "shipment.book,shipment.view,shipment.hold", 90));
        apiKeyRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdKey = (await apiKeyRes.Content.ReadFromJsonAsync<CreateApiKeyResponse>(JsonOptions))!;
        createdKey.PlaintextKey.Should().StartWith("sf_live_");

        var apiKeyClient = _factory.CreateClient();
        apiKeyClient.DefaultRequestHeaders.Add("X-Api-Key", createdKey.PlaintextKey);

        var bookRes = await apiKeyClient.PostAsJsonAsync("/api/v1/shipments", new BookShipmentRequest(
            cust.Id, originBranch.Id, destBranch.Id, service.Id,
            "NY Exporter", "+12125550100", new AddressPayload("500 5th Ave", null, "New York", "NY", "10001", "US"),
            "Berlin Consignee", "+4930123456", new AddressPayload("Alexanderplatz 1", null, "Berlin", "BE", "10178", "DE"),
            "CREDIT_ACCOUNT", 0m, [new EstimatePackageInput("Electronics", 1, 2m, 20m, 20m, 20m)],
            RequiresPickup: false,
            TransactionCurrencyCode: "EUR",
            IsInternational: true,
            OriginCountryCode: "US",
            DestinationCountryCode: "DE",
            Incoterm: "DDP",
            HsCode: "8517.13",
            DeclaredCustomsValue: 400m,
            ContentDescription: "Industrial Sensors"));
        bookRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var shipment = (await bookRes.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;

        shipment.CurrencyCode.Should().Be("EUR");
        shipment.BaseCurrencyCode.Should().Be("USD");
        shipment.ExchangeRate.Should().Be(0.92m);
        shipment.IsInternational.Should().BeTrue();
        shipment.HsCode.Should().Be("8517.13");
        shipment.CustomsDutyAmount.Should().Be(18.40m); // 5% of 400 USD = 20 USD * 0.92 FX = 18.40 EUR

        // 5. Webhook subscription + 21-status Customs Lifecycle (ORIGIN_RECEIVED -> CUSTOMS_CLEARANCE -> CUSTOMS_HELD -> CUSTOMS_CLEARANCE -> IN_TRANSIT)
        var whRes = await ownerClient.PostAsJsonAsync("/api/v1/webhooks", new CreateWebhookRequest("ERP Event Listener", "https://localhost:59999/webhook", "shipment.status_updated"));
        whRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var webhook = (await whRes.Content.ReadFromJsonAsync<WebhookSubscriptionDto>(JsonOptions))!;

        // Walk to ORIGIN_RECEIVED first
        (await ownerClient.PostAsJsonAsync("/api/v1/warehouse/receive-origin",
            new ShipFlow.Application.Warehouse.ReceiveOriginRequest(shipment.AwbNumber, originBranch.Id))).EnsureSuccessStatusCode();

        var clearanceRes = await ownerClient.PostAsJsonAsync($"/api/v1/shipments/{shipment.Id}/customs-clearance",
            new ShipmentReasonRequest("Export & EU pre-clearance submitted", originBranch.Id));
        clearanceRes.EnsureSuccessStatusCode();
        var afterClearance = (await clearanceRes.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;
        afterClearance.CurrentStatus.Should().Be("CUSTOMS_CLEARANCE");
        afterClearance.CustomsStatus.Should().Be("IN_CLEARANCE");

        var holdRes = await ownerClient.PostAsJsonAsync($"/api/v1/shipments/{shipment.Id}/customs-hold",
            new ShipmentReasonRequest("Random valuation audit", originBranch.Id));
        holdRes.EnsureSuccessStatusCode();
        (await holdRes.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!.CurrentStatus.Should().Be("CUSTOMS_HELD");

        var releaseHoldRes = await ownerClient.PostAsJsonAsync($"/api/v1/shipments/{shipment.Id}/customs-release",
            new ShipmentReasonRequest("Audit invoice approved", originBranch.Id));
        releaseHoldRes.EnsureSuccessStatusCode();
        (await releaseHoldRes.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!.CurrentStatus.Should().Be("CUSTOMS_CLEARANCE");

        var clearedRes = await ownerClient.PostAsJsonAsync($"/api/v1/shipments/{shipment.Id}/customs-release",
            new ShipmentReasonRequest("Cleared for Frankfurt flight", originBranch.Id));
        clearedRes.EnsureSuccessStatusCode();
        var cleared = (await clearedRes.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;
        cleared.CurrentStatus.Should().Be("IN_TRANSIT");
        cleared.CustomsStatus.Should().Be("CLEARED");

        // Verify Webhook Delivery Log captured the signed dispatch attempt
        var logs = await ownerClient.GetFromJsonAsync<List<WebhookDeliveryLogDto>>($"/api/v1/webhooks/{webhook.Id}/deliveries", JsonOptions);
        logs.Should().NotBeEmpty();
        logs!.Should().Contain(l => l.EventType == "shipment.status_updated");

        // 6. Commercial Invoice, 4x6 Thermal Label & White-Label Public Tracking
        var ci = await ownerClient.GetFromJsonAsync<CommercialInvoiceDto>($"/api/v1/shipments/{shipment.Id}/commercial-invoice", JsonOptions);
        ci!.HsCode.Should().Be("8517.13");
        ci.HtmlDocument.Should().Contain("COMMERCIAL INVOICE");

        var thermal = await ownerClient.GetFromJsonAsync<ThermalLabelDto>($"/api/v1/shipments/{shipment.Id}/thermal-label", JsonOptions);
        thermal!.IsInternational.Should().BeTrue();
        thermal.Html4x6Document.Should().Contain("4in 6in");

        var publicTrack = await anonClient.GetFromJsonAsync<PublicTrackingDto>($"/api/v1/tracking/public/{shipment.AwbNumber}", JsonOptions);
        publicTrack!.BrandPrimaryColor.Should().Be("#0F766E");
        publicTrack.BrandDisplayName.Should().Be("GlobalExpress");
        publicTrack.OriginCountryCode.Should().Be("US");
        publicTrack.DestinationCountryCode.Should().Be("DE");

        // 7. User Preferences & Customer GDPR Export + Anonymization
        var prefRes = await ownerClient.PutAsJsonAsync("/api/v1/auth/me/preferences", new UpdateUserPreferencesRequest("ar", "IMPERIAL", "Asia/Dubai"));
        prefRes.EnsureSuccessStatusCode();
        var updatedProfile = (await prefRes.Content.ReadFromJsonAsync<UserProfileDto>(JsonOptions))!;
        updatedProfile.PreferredLanguage.Should().Be("ar");
        updatedProfile.PreferredUnitSystem.Should().Be("IMPERIAL");

        var companyRow = await ownerClient.GetFromJsonAsync<CompanyProfileDto>("/api/v1/companies/current", JsonOptions);
        var custEmail = $"gdpr-{Guid.NewGuid():N}@berlin.example";
        var custAuth = await (await anonClient.PostAsJsonAsync("/api/v1/auth/register-customer",
            new RegisterCustomerRequest(companyRow!.CompanyCode, "Lukas Weber", custEmail, "+49170123456", "Cust#2026!"))).Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        var custClient = CreateAuthorizedClient(custAuth!.AccessToken);

        var export = await custClient.GetFromJsonAsync<CustomerGdprExportDto>("/api/v1/customers/me/export-data", JsonOptions);
        export!.Email.Should().Be(custEmail);

        var anonRes = await custClient.PostAsync("/api/v1/customers/me/anonymize", null);
        anonRes.EnsureSuccessStatusCode();
        var anonBody = (await anonRes.Content.ReadFromJsonAsync<GdprAnonymizeResponse>(JsonOptions))!;
        anonBody.Anonymized.Should().BeTrue();
    }

    private HttpClient CreateAuthorizedClient(string accessToken)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private static async Task<AuthTokenResponse> LoginAsync(
        HttpClient client,
        string email,
        string password,
        string portalScope)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password, portalScope));
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions))!;
    }
}
