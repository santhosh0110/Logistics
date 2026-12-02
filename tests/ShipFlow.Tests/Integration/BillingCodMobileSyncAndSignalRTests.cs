using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ShipFlow.Application.Billing;
using ShipFlow.Application.Customers;
using ShipFlow.Application.Delivery;
using ShipFlow.Application.Dispatch;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Rating;
using ShipFlow.Application.ReportingAndSync;
using ShipFlow.Application.Security;
using ShipFlow.Application.Shipments;
using ShipFlow.Application.Warehouse;

namespace ShipFlow.Tests.Integration;

public sealed class BillingCodMobileSyncAndSignalRTests : IClassFixture<ShipFlowWebApplicationFactory>
{
    private readonly ShipFlowWebApplicationFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public BillingCodMobileSyncAndSignalRTests(ShipFlowWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ConsolidatedInvoicing_WebhookPayment_CodTwoStepSettlement_And_MobileSyncIdempotency_ShouldSucceed()
    {
        var anonClient = _factory.CreateClient();
        var superToken = await LoginAsync(
            anonClient,
            ShipFlowWebApplicationFactory.SuperAdminEmail,
            ShipFlowWebApplicationFactory.SuperAdminPassword,
            "SuperAdmin");
        var superClient = CreateAuthorizedClient(superToken.AccessToken);

        // Register & approve company
        var ownerEmail = $"owner-{Guid.NewGuid():N}@fin.example";
        var prefix = $"FN{Random.Shared.Next(10, 99)}";
        var regRes = await anonClient.PostAsJsonAsync("/api/v1/auth/register-company", new RegisterCompanyRequest(
            "FinLogix Corp", "FinLogix", prefix, ownerEmail, "+15553000", "US", "USD",
            null, "GROWTH", "MONTHLY", "Fin Owner", "Owner#2026!",
            "Origin Hub", "ORG01", "Miami", "FL", "33101"));
        regRes.EnsureSuccessStatusCode();
        var companyId = (await regRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("companyId").GetGuid();
        (await superClient.PostAsync($"/api/v1/platform/companies/{companyId}/approve", null)).EnsureSuccessStatusCode();

        var ownerSession = await LoginAsync(anonClient, ownerEmail, "Owner#2026!", "Admin");
        var ownerClient = CreateAuthorizedClient(ownerSession.AccessToken);

        (await ownerClient.PutAsJsonAsync("/api/v1/companies/settings", new UpdateCompanySettingRequest(
            5000m, "VAT", 10m, 3, false, true, false, true, true))).EnsureSuccessStatusCode();

        var originBranch = (await ownerClient.GetFromJsonAsync<List<BranchDto>>("/api/v1/branches", JsonOptions))![0];
        var destBranch = (await (await ownerClient.PostAsJsonAsync("/api/v1/branches", new CreateBranchRequest(
            "DST01", "Tampa Hub", "DESTINATION", "1 Bay St", "Tampa", "FL", "33602", "DEFAULT", "America/New_York"))).Content.ReadFromJsonAsync<BranchDto>(JsonOptions))!;

        var service = (await (await ownerClient.PostAsJsonAsync("/api/v1/rates/service-types",
            new CreateServiceTypeRequest("EXP", "Express", null, 1, 2))).Content.ReadFromJsonAsync<ServiceTypeDto>(JsonOptions))!;
        (await ownerClient.PostAsJsonAsync("/api/v1/rates/rate-cards", new CreateRateCardRequest(
            service.Id, "DEFAULT", "DEFAULT", 0m, 0m, 2m, 2m, null,
            [new RateSlabInput(0m, 100m, 50m, 2m)]))).EnsureSuccessStatusCode();

        var b2bCustomer = (await (await ownerClient.PostAsJsonAsync("/api/v1/customers", new CreateCustomerRequest(
            "B2B-FIN", "Fin B2B Client", "ap@finclient.example", "+15554000", "B2B", "VAT-1", true, 5000m))).Content.ReadFromJsonAsync<CustomerDto>(JsonOptions))!;

        // 1. Book Credit Shipment -> Consolidate B2B Invoice -> Online Checkout & Webhook Payment (TEST-BILL-001)
        var creditShipment = (await (await ownerClient.PostAsJsonAsync("/api/v1/shipments", new BookShipmentRequest(
            b2bCustomer.Id, originBranch.Id, destBranch.Id, service.Id,
            "Fin B2B", "+15554000", new AddressPayload("10 Brickell", null, "Miami", "FL", "33101", "US"),
            "Dest Client", "+15554001", new AddressPayload("20 Bayshore", null, "Tampa", "FL", "33602", "US"),
            "CREDIT_ACCOUNT", 0m,
            [new EstimatePackageInput("Pallet", 1, 5m, 20m, 20m, 20m)],
            RequiresPickup: false))).Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;

        var invRes = await ownerClient.PostAsJsonAsync("/api/v1/invoices/consolidate",
            new ConsolidateInvoiceRequest(b2bCustomer.Id));
        invRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var invoice = (await invRes.Content.ReadFromJsonAsync<InvoiceDto>(JsonOptions))!;
        invoice.Status.Should().Be("ISSUED");
        invoice.GrandTotal.Should().Be(creditShipment.TotalAmount);

        var pdfRes = await ownerClient.GetAsync($"/api/v1/invoices/{invoice.Id}/pdf");
        pdfRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var checkout = (await (await ownerClient.PostAsJsonAsync("/api/v1/payments/online-checkout",
            new OnlineCheckoutRequest(invoice.Id))).Content.ReadFromJsonAsync<OnlineCheckoutResponse>(JsonOptions))!;

        var webhookRes = await anonClient.PostAsJsonAsync("/api/v1/payments/webhook", new PaymentWebhookRequest(
            invoice.Id, invoice.GrandTotal, checkout.GatewayReference, checkout.Signature, "SUCCEEDED"));
        webhookRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var paidInvoice = (await ownerClient.GetFromJsonAsync<InvoiceDto>($"/api/v1/invoices/{invoice.Id}", JsonOptions))!;
        paidInvoice.Status.Should().Be("PAID");

        // Cannot void a paid invoice (409)
        var voidPaid = await ownerClient.PostAsJsonAsync($"/api/v1/invoices/{invoice.Id}/void",
            new VoidInvoiceRequest("Correction"));
        voidPaid.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 2. Book COD Shipment + Mobile Offline Sync (TEST-MOB-001, TEST-MOB-002) + 2-Step COD Reconciliation (TEST-PAY-001)
        var codShipment = (await (await ownerClient.PostAsJsonAsync("/api/v1/shipments", new BookShipmentRequest(
            b2bCustomer.Id, originBranch.Id, destBranch.Id, service.Id,
            "Fin B2B", "+15554000", new AddressPayload("10 Brickell", null, "Miami", "FL", "33101", "US"),
            "COD Receiver", "+15554002", new AddressPayload("30 Harbor", null, "Tampa", "FL", "33602", "US"),
            "COD", 250.00m,
            [new EstimatePackageInput("COD Box", 1, 2m, 20m, 20m, 20m)],
            RequiresPickup: false))).Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;

        // Mobile bootstrap + FIFO sync batch: ORIGIN_RECEIVE + SORT + invalid transition CONFLICT
        var bootstrap = (await ownerClient.GetFromJsonAsync<MobileBootstrapDto>("/api/v1/mobile/bootstrap", JsonOptions))!;
        bootstrap.User.Email.Should().Be(ownerEmail);

        var opReceiveId = Guid.NewGuid();
        var opSortId = Guid.NewGuid();
        var opConflictId = Guid.NewGuid();

        var syncBatch = new MobileSyncBatchRequest(
        [
            new MobileSyncOperationItem(
                opReceiveId,
                "ORIGIN_RECEIVE",
                codShipment.AwbNumber,
                JsonSerializer.Serialize(new { branchId = originBranch.Id, condition = "GOOD" }),
                DateTime.UtcNow.AddMinutes(-5)),
            new MobileSyncOperationItem(
                opSortId,
                "SORT",
                codShipment.AwbNumber,
                JsonSerializer.Serialize(new { branchId = originBranch.Id, sortingCategory = "TPA_VAN" }),
                DateTime.UtcNow.AddMinutes(-4)),
            new MobileSyncOperationItem(
                opConflictId,
                "DELIVERY_FAIL",
                codShipment.AwbNumber,
                JsonSerializer.Serialize(new { shipmentId = codShipment.Id, failureReasonCode = "NO_RESPONSE" }),
                DateTime.UtcNow.AddMinutes(-3))
        ]);

        var syncRes1 = await ownerClient.PostAsJsonAsync("/api/v1/mobile/sync", syncBatch);
        syncRes1.StatusCode.Should().Be(HttpStatusCode.OK);
        var batchOut1 = (await syncRes1.Content.ReadFromJsonAsync<MobileSyncBatchResponse>(JsonOptions))!;
        batchOut1.Results.Single(r => r.ClientOperationId == opReceiveId).SyncStatus.Should().Be("SYNCED");
        batchOut1.Results.Single(r => r.ClientOperationId == opSortId).SyncStatus.Should().Be("SYNCED");
        batchOut1.Results.Single(r => r.ClientOperationId == opConflictId).SyncStatus.Should().Be("CONFLICT");

        // TEST-MOB-002: Retrying same opReceiveId returns DUPLICATE without double-applying
        var syncRes2 = await ownerClient.PostAsJsonAsync("/api/v1/mobile/sync",
            new MobileSyncBatchRequest([syncBatch.Operations[0]]));
        var batchOut2 = (await syncRes2.Content.ReadFromJsonAsync<MobileSyncBatchResponse>(JsonOptions))!;
        batchOut2.Results[0].SyncStatus.Should().Be("DUPLICATE");

        // Complete forward linehaul + delivery to collect COD
        var vehicle = (await (await ownerClient.PostAsJsonAsync("/api/v1/vehicles",
            new CreateVehicleRequest("FL-01", "Van", 1000m))).Content.ReadFromJsonAsync<VehicleDto>(JsonOptions))!;
        var driver = (await (await ownerClient.PostAsJsonAsync("/api/v1/drivers",
            new CreateDriverRequest("Driver Sam", "DL-FL-1", "+15555555", null))).Content.ReadFromJsonAsync<DriverDto>(JsonOptions))!;
        var manifest = (await (await ownerClient.PostAsJsonAsync("/api/v1/manifests",
            new CreateManifestRequest(originBranch.Id, destBranch.Id))).Content.ReadFromJsonAsync<ManifestDto>(JsonOptions))!;
        (await ownerClient.PostAsJsonAsync($"/api/v1/manifests/{manifest.Id}/items",
            new AddManifestItemRequest(AwbNumber: codShipment.AwbNumber))).EnsureSuccessStatusCode();
        (await ownerClient.PostAsJsonAsync($"/api/v1/manifests/{manifest.Id}/close",
            new CloseManifestRequest(vehicle.Id, driver.Id))).EnsureSuccessStatusCode();
        (await ownerClient.PostAsync($"/api/v1/manifests/{manifest.Id}/dispatch", null)).EnsureSuccessStatusCode();
        (await ownerClient.PostAsJsonAsync($"/api/v1/transit/manifests/{manifest.Id}/events",
            new RecordTransitEventRequest("DEPARTED", null, "I-75"))).EnsureSuccessStatusCode();
        (await ownerClient.PostAsJsonAsync($"/api/v1/manifests/{manifest.Id}/receive",
            new ReceiveManifestRequest(destBranch.Id, [codShipment.AwbNumber]))).EnsureSuccessStatusCode();

        (await ownerClient.PostAsJsonAsync("/api/v1/deliveries/assign",
            new AssignDeliveryRequest(codShipment.Id, ownerSession.User.Id))).EnsureSuccessStatusCode();
        (await ownerClient.PostAsJsonAsync($"/api/v1/proof-of-delivery/{codShipment.Id}/complete",
            new CompletePodRequest("COD Receiver", null, "sig/ok.png", null, 27.95m, -82.45m, 250.00m, "DIGITAL_UPI"))).EnsureSuccessStatusCode();

        // Step 1 & Step 2 COD Reconciliation (TEST-PAY-001)
        var codListJson = await ownerClient.GetFromJsonAsync<JsonElement>("/api/v1/payments/cod");
        var codId = codListJson.GetProperty("items")[0].GetProperty("id").GetGuid();

        var settleRes = await ownerClient.PostAsJsonAsync($"/api/v1/payments/cod/{codId}/settle-branch",
            new SettleCodBranchRequest("BR-DEP-1001"));
        settleRes.StatusCode.Should().Be(HttpStatusCode.OK);
        (await settleRes.Content.ReadFromJsonAsync<CodTransactionDto>(JsonOptions))!.CodStatus.Should().Be("SETTLED_AT_BRANCH");

        var remitRes = await ownerClient.PostAsJsonAsync("/api/v1/payments/cod/remit-shipper",
            new RemitCodShipperRequest([codId], "ACH-REM-9001"));
        remitRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var remitted = (await remitRes.Content.ReadFromJsonAsync<List<CodTransactionDto>>(JsonOptions))!;
        remitted[0].CodStatus.Should().Be("REMITTED_TO_SHIPPER");

        // Verify Reports & Support Tickets
        var kpis = (await ownerClient.GetFromJsonAsync<DashboardKpisDto>("/api/v1/reports/dashboard-kpis", JsonOptions))!;
        kpis.TotalShipments.Should().Be(2);
        kpis.DeliveredShipments.Should().Be(1);
        kpis.PendingCodAmount.Should().Be(0m);

        var ticketRes = await ownerClient.PostAsJsonAsync("/api/v1/support/tickets",
            new CreateSupportTicketRequest("Need API key", "Requesting webhook setup", "HIGH"));
        ticketRes.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    private static async Task<AuthTokenResponse> LoginAsync(HttpClient client, string email, string password, string scope)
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
