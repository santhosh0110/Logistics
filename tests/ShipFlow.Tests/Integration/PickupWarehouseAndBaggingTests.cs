using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using ShipFlow.Application.Customers;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Pickup;
using ShipFlow.Application.Rating;
using ShipFlow.Application.Security;
using ShipFlow.Application.Shipments;
using ShipFlow.Application.Warehouse;

namespace ShipFlow.Tests.Integration;

public sealed class PickupWarehouseAndBaggingTests : IClassFixture<ShipFlowWebApplicationFactory>
{
    private readonly ShipFlowWebApplicationFactory _factory;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public PickupWarehouseAndBaggingTests(ShipFlowWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Pickup_DuplicateOriginScan_Sorting_And_BaggingSealing_ShouldEnforceAllInvariants()
    {
        var anonClient = _factory.CreateClient();
        var superToken = await LoginAsync(
            anonClient,
            ShipFlowWebApplicationFactory.SuperAdminEmail,
            ShipFlowWebApplicationFactory.SuperAdminPassword,
            "SuperAdmin");
        var superClient = CreateAuthorizedClient(superToken.AccessToken);

        // Register & approve company
        var ownerEmail = $"owner-{Guid.NewGuid():N}@ops.example";
        var prefix = $"OP{Random.Shared.Next(10, 99)}";
        var regRes = await anonClient.PostAsJsonAsync("/api/v1/auth/register-company", new RegisterCompanyRequest(
            "Ops Logistics LLC",
            "Ops Express",
            prefix,
            ownerEmail,
            "+15557000",
            "US",
            "USD",
            null,
            "GROWTH",
            "MONTHLY",
            "Ops Owner",
            "Owner#2026!",
            "Origin Hub",
            "ORG01",
            "Newark",
            "NJ",
            "07102"));
        regRes.EnsureSuccessStatusCode();
        var companyId = (await regRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("companyId").GetGuid();
        (await superClient.PostAsync($"/api/v1/platform/companies/{companyId}/approve", null)).EnsureSuccessStatusCode();

        var ownerSession = await LoginAsync(anonClient, ownerEmail, "Owner#2026!", "Admin");
        var ownerClient = CreateAuthorizedClient(ownerSession.AccessToken);

        var branches = (await ownerClient.GetFromJsonAsync<List<BranchDto>>("/api/v1/branches", JsonOptions))!;
        var originBranch = branches[0];

        var destBranchRes = await ownerClient.PostAsJsonAsync("/api/v1/branches", new CreateBranchRequest(
            "DST01", "Boston Hub", "DESTINATION", "10 Dock Rd", "Boston", "MA", "02101", "DEFAULT", "America/New_York"));
        destBranchRes.EnsureSuccessStatusCode();
        var destBranch = (await destBranchRes.Content.ReadFromJsonAsync<BranchDto>(JsonOptions))!;

        // Create ServiceType, RateCard, Customer
        var serviceRes = await ownerClient.PostAsJsonAsync("/api/v1/rates/service-types",
            new CreateServiceTypeRequest("STD", "Standard Ground", null, 2, 4));
        var service = (await serviceRes.Content.ReadFromJsonAsync<ServiceTypeDto>(JsonOptions))!;

        (await ownerClient.PostAsJsonAsync("/api/v1/rates/rate-cards", new CreateRateCardRequest(
            service.Id, "DEFAULT", "DEFAULT", 0m, 0m, 0m, 0m, null,
            [new RateSlabInput(0m, 100m, 15m, 1m)]))).EnsureSuccessStatusCode();

        var custRes = await ownerClient.PostAsJsonAsync("/api/v1/customers", new CreateCustomerRequest(
            "CUST-10", "Demo Shipper", "ship@demo.example", "+15557111", "RETAIL", null, false, 0m));
        var customer = (await custRes.Content.ReadFromJsonAsync<CustomerDto>(JsonOptions))!;

        // Create Pickup Agent & Warehouse Staff on Origin Branch
        var agentEmail = $"pickup-{Guid.NewGuid():N}@ops.example";
        var createAgentRes = await ownerClient.PostAsJsonAsync("/api/v1/users", new CreateUserRequest(
            agentEmail, "Pickup Agent A", "+15557222", "Agent#2026!", false, [originBranch.Id], ["Pickup Agent"]));
        createAgentRes.EnsureSuccessStatusCode();
        var agentUser = (await createAgentRes.Content.ReadFromJsonAsync<UserDto>(JsonOptions))!;

        var whEmail = $"wh-{Guid.NewGuid():N}@ops.example";
        var createWhRes = await ownerClient.PostAsJsonAsync("/api/v1/users", new CreateUserRequest(
            whEmail, "Warehouse Staff A", "+15557333", "Warehouse#2026!", false, [originBranch.Id], ["Warehouse Staff"]));
        createWhRes.EnsureSuccessStatusCode();

        var agentSession = await LoginAsync(anonClient, agentEmail, "Agent#2026!", "Mobile");
        var agentClient = CreateAuthorizedClient(agentSession.AccessToken);
        var whSession = await LoginAsync(anonClient, whEmail, "Warehouse#2026!", "Admin");
        var whClient = CreateAuthorizedClient(whSession.AccessToken);

        // Book shipment (auto-creates PickupRequest)
        var bookRes = await ownerClient.PostAsJsonAsync("/api/v1/shipments", new BookShipmentRequest(
            customer.Id, originBranch.Id, destBranch.Id, service.Id,
            "Sender A", "+15551001", new AddressPayload("1 A St", null, "Newark", "NJ", "07102", "US"),
            "Receiver B", "+15552002", new AddressPayload("2 B St", null, "Boston", "MA", "02101", "US"),
            "CASH_ON_PICKUP", 0m,
            [new EstimatePackageInput("Parcel", 1, 2m, 20m, 20m, 20m)]));
        bookRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var shipment = (await bookRes.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;

        // TEST-PICK-001: Assign & confirm pickup
        var pickupsJson = await ownerClient.GetFromJsonAsync<JsonElement>($"/api/v1/pickups?branchId={originBranch.Id}");
        var pickupId = pickupsJson.GetProperty("items")[0].GetProperty("id").GetGuid();

        var assignRes = await ownerClient.PostAsJsonAsync($"/api/v1/pickups/{pickupId}/assign",
            new AssignPickupRequest(agentUser.Id, "Morning route"));
        assignRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var myAssignments = (await agentClient.GetFromJsonAsync<List<PickupDto>>("/api/v1/pickups/my-assignments", JsonOptions))!;
        myAssignments.Should().ContainSingle(p => p.Id == pickupId);

        var confirmRes = await agentClient.PostAsJsonAsync($"/api/v1/pickups/{pickupId}/confirm",
            new ConfirmPickupRequest(shipment.AwbNumber, "Collected 1 box"));
        confirmRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmedPickup = (await confirmRes.Content.ReadFromJsonAsync<PickupDto>(JsonOptions))!;
        confirmedPickup.Status.Should().Be("PICKED_UP");

        // TEST-WHSE-001: Origin receiving + duplicate scan protection
        var receive1 = await whClient.PostAsJsonAsync("/api/v1/warehouse/receive-origin",
            new ReceiveOriginRequest(shipment.AwbNumber, originBranch.Id, "GOOD"));
        receive1.StatusCode.Should().Be(HttpStatusCode.OK);
        var scan1 = (await receive1.Content.ReadFromJsonAsync<WarehouseScanResultDto>(JsonOptions))!;
        scan1.CurrentStatus.Should().Be("ORIGIN_RECEIVED");
        scan1.IsDuplicateScan.Should().BeFalse();

        var receiveDup = await whClient.PostAsJsonAsync("/api/v1/warehouse/receive-origin",
            new ReceiveOriginRequest(shipment.AwbNumber, originBranch.Id, "GOOD"));
        receiveDup.StatusCode.Should().Be(HttpStatusCode.OK);
        var scanDup = (await receiveDup.Content.ReadFromJsonAsync<WarehouseScanResultDto>(JsonOptions))!;
        scanDup.CurrentStatus.Should().Be("ORIGIN_RECEIVED");
        scanDup.IsDuplicateScan.Should().BeTrue();

        // Sort shipment
        var sortRes = await whClient.PostAsJsonAsync("/api/v1/warehouse/sort",
            new SortShipmentRequest(shipment.AwbNumber, originBranch.Id, "BOSTON_LINEHAUL"));
        sortRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var sorted = (await sortRes.Content.ReadFromJsonAsync<WarehouseScanResultDto>(JsonOptions))!;
        sorted.CurrentStatus.Should().Be("SORTED");

        // TEST-BAG-001: Bag validation (cannot seal empty bag -> add -> seal -> locked)
        var createBagRes = await whClient.PostAsJsonAsync("/api/v1/bags",
            new CreateBagRequest(originBranch.Id, destBranch.Id, "BAG-BOS-01"));
        createBagRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var bag = (await createBagRes.Content.ReadFromJsonAsync<BagDto>(JsonOptions))!;

        var emptySeal = await whClient.PostAsync($"/api/v1/bags/{bag.Id}/seal", null);
        emptySeal.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var addRes = await whClient.PostAsJsonAsync($"/api/v1/bags/{bag.Id}/shipments",
            new AddShipmentToBagRequest(shipment.AwbNumber));
        addRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var loadedBag = (await addRes.Content.ReadFromJsonAsync<BagDto>(JsonOptions))!;
        loadedBag.ShipmentCount.Should().Be(1);
        loadedBag.Shipments[0].CurrentStatus.Should().Be("BAGGED");

        var sealRes = await whClient.PostAsync($"/api/v1/bags/{bag.Id}/seal", null);
        sealRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var sealedBag = (await sealRes.Content.ReadFromJsonAsync<BagDto>(JsonOptions))!;
        sealedBag.Status.Should().Be("SEALED");
        sealedBag.SealNumber.Should().NotBeNullOrWhiteSpace();

        // Removing shipment from a sealed bag is rejected (409) until reopened
        var removeLocked = await whClient.DeleteAsync($"/api/v1/bags/{bag.Id}/shipments/{shipment.Id}");
        removeLocked.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var manifest = (await whClient.GetFromJsonAsync<BagManifestDto>($"/api/v1/bags/{bag.Id}/manifest", JsonOptions))!;
        manifest.TotalShipments.Should().Be(1);
        manifest.SealNumber.Should().Be(sealedBag.SealNumber);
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
