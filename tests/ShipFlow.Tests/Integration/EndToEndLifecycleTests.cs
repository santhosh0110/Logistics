using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Customers;
using ShipFlow.Application.Delivery;
using ShipFlow.Application.Dispatch;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Rating;
using ShipFlow.Application.Security;
using ShipFlow.Application.Shipments;
using ShipFlow.Application.Warehouse;

namespace ShipFlow.Tests.Integration;

public sealed class EndToEndLifecycleTests : IClassFixture<ShipFlowWebApplicationFactory>
{
    private readonly ShipFlowWebApplicationFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public EndToEndLifecycleTests(ShipFlowWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task FullForwardLifecycle_WithManifestTransitDestReceivingAndPodOtp_ShouldSucceed()
    {
        var smsSpy = new CapturingSmsSender();
        using var customFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ISmsSender>();
                services.AddSingleton<ISmsSender>(smsSpy);
            });
        });

        var anonClient = customFactory.CreateClient();
        var env = await BootstrapTenantAsync(customFactory, anonClient, requirePodOtp: true);

        var ownerClient = CreateAuthorizedClient(customFactory, env.OwnerJwt);
        var originWhClient = CreateAuthorizedClient(customFactory, env.OriginWhJwt);
        var destWhClient = CreateAuthorizedClient(customFactory, env.DestWhJwt);
        var driverClient = CreateAuthorizedClient(customFactory, env.DriverJwt);
        var deliveryClient = CreateAuthorizedClient(customFactory, env.DeliveryAgentJwt);

        // Book COD shipment (RequiresPickup = false for counter drop-off)
        var bookRes = await ownerClient.PostAsJsonAsync("/api/v1/shipments", new BookShipmentRequest(
            env.CustomerId, env.OriginBranch.Id, env.DestBranch.Id, env.ServiceTypeId,
            "Sender One", "+15550101", new AddressPayload("1 Origin Way", null, "Newark", "NJ", "07102", "US"),
            "Receiver Two", "+15559999", new AddressPayload("2 Dest Ave", null, "Boston", "MA", "02101", "US"),
            "COD", 150.00m,
            [new EstimatePackageInput("Box", 1, 3m, 20m, 20m, 20m)],
            RequiresPickup: false));
        bookRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var shipment = (await bookRes.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;

        // Origin Receive -> Sort -> Bag & Seal
        (await originWhClient.PostAsJsonAsync("/api/v1/warehouse/receive-origin",
            new ReceiveOriginRequest(shipment.AwbNumber, env.OriginBranch.Id))).EnsureSuccessStatusCode();
        (await originWhClient.PostAsJsonAsync("/api/v1/warehouse/sort",
            new SortShipmentRequest(shipment.AwbNumber, env.OriginBranch.Id, "BOS_AIR"))).EnsureSuccessStatusCode();

        var bag = (await (await originWhClient.PostAsJsonAsync("/api/v1/bags",
            new CreateBagRequest(env.OriginBranch.Id, env.DestBranch.Id))).Content.ReadFromJsonAsync<BagDto>(JsonOptions))!;
        (await originWhClient.PostAsJsonAsync($"/api/v1/bags/{bag.Id}/shipments",
            new AddShipmentToBagRequest(shipment.AwbNumber))).EnsureSuccessStatusCode();
        (await originWhClient.PostAsync($"/api/v1/bags/{bag.Id}/seal", null)).EnsureSuccessStatusCode();

        // Fleet & Manifest (TEST-MAN-001 & TEST-DISP-001)
        var vehicle = (await (await ownerClient.PostAsJsonAsync("/api/v1/vehicles",
            new CreateVehicleRequest("NJ-TRK-01", "Box Truck", 2000m))).Content.ReadFromJsonAsync<VehicleDto>(JsonOptions))!;
        var driver = (await (await ownerClient.PostAsJsonAsync("/api/v1/drivers",
            new CreateDriverRequest("Driver Dan", "DL-9988", "+15554444", env.DriverUserId))).Content.ReadFromJsonAsync<DriverDto>(JsonOptions))!;

        var manifest = (await (await ownerClient.PostAsJsonAsync("/api/v1/manifests",
            new CreateManifestRequest(env.OriginBranch.Id, env.DestBranch.Id))).Content.ReadFromJsonAsync<ManifestDto>(JsonOptions))!;
        (await ownerClient.PostAsJsonAsync($"/api/v1/manifests/{manifest.Id}/items",
            new AddManifestItemRequest(BagId: bag.Id))).EnsureSuccessStatusCode();

        // Dispatch before close fails (409)
        var unclosedDispatch = await ownerClient.PostAsync($"/api/v1/manifests/{manifest.Id}/dispatch", null);
        unclosedDispatch.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Close & Dispatch
        (await ownerClient.PostAsJsonAsync($"/api/v1/manifests/{manifest.Id}/close",
            new CloseManifestRequest(vehicle.Id, driver.Id))).EnsureSuccessStatusCode();
        var dispatched = await ownerClient.PostAsync($"/api/v1/manifests/{manifest.Id}/dispatch", null);
        dispatched.StatusCode.Should().Be(HttpStatusCode.OK);

        // Driver sees trip and records Transit Event -> IN_TRANSIT
        var trips = (await driverClient.GetFromJsonAsync<List<ManifestDto>>("/api/v1/transit/my-trips", JsonOptions))!;
        trips.Should().ContainSingle(m => m.Id == manifest.Id);

        var transitRes = await driverClient.PostAsJsonAsync($"/api/v1/transit/manifests/{manifest.Id}/events",
            new RecordTransitEventRequest("DEPARTED", null, "I-95 Northbound", 40.7357m, -74.1724m, "On schedule"));
        transitRes.StatusCode.Should().Be(HttpStatusCode.Created);

        // TEST-DEST-001 / BR-TEN-005: Origin staff cannot receive destination manifest
        var originReceiveAttempt = await originWhClient.PostAsJsonAsync($"/api/v1/manifests/{manifest.Id}/receive",
            new ReceiveManifestRequest(env.DestBranch.Id, [shipment.AwbNumber]));
        originReceiveAttempt.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Destination Warehouse Staff receives manifest
        var destReceiveRes = await destWhClient.PostAsJsonAsync($"/api/v1/manifests/{manifest.Id}/receive",
            new ReceiveManifestRequest(env.DestBranch.Id, [shipment.AwbNumber]));
        destReceiveRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var recvResult = (await destReceiveRes.Content.ReadFromJsonAsync<ReceiveManifestResultDto>(JsonOptions))!;
        recvResult.ReceivedShipments.Should().Be(1);
        recvResult.MissingAwbs.Should().BeEmpty();

        // Assign Delivery Agent -> OUT_FOR_DELIVERY + OTP generated
        var assignDelRes = await ownerClient.PostAsJsonAsync("/api/v1/deliveries/assign",
            new AssignDeliveryRequest(shipment.Id, env.DeliveryAgentUserId));
        assignDelRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var otpMessage = smsSpy.Messages.Last(m => m.Contains(shipment.AwbNumber));
        var otpCode = Regex.Match(otpMessage, @"\b\d{6}\b").Value;
        otpCode.Should().HaveLength(6);

        // Upload POD signature image
        using var form = new MultipartFormDataContent();
        var fileBytes = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47]);
        fileBytes.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileBytes, "file", "signature.png");
        var uploadRes = await deliveryClient.PostAsync($"/api/v1/proof-of-delivery/{shipment.Id}/media", form);
        uploadRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var media = (await uploadRes.Content.ReadFromJsonAsync<PodMediaUploadResultDto>(JsonOptions))!;

        // TEST-POD-001: Missing OTP or invalid OTP rejected (400)
        var missingOtpPod = await deliveryClient.PostAsJsonAsync($"/api/v1/proof-of-delivery/{shipment.Id}/complete",
            new CompletePodRequest("Receiver Two", null, media.StoragePath, null, 42.3601m, -71.0589m));
        missingOtpPod.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Complete Delivery with valid OTP + Signature + GPS (TEST-DEL-001)
        var podRes = await deliveryClient.PostAsJsonAsync($"/api/v1/proof-of-delivery/{shipment.Id}/complete",
            new CompletePodRequest("Receiver Two", otpCode, media.StoragePath, null, 42.3601m, -71.0589m));
        podRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // BR-FIN-001: Shipment is DELIVERED while PaymentStatus reflects COD collection (not PAID/settled)
        var finalShipment = (await ownerClient.GetFromJsonAsync<ShipmentDto>($"/api/v1/shipments/{shipment.Id}", JsonOptions))!;
        finalShipment.CurrentStatus.Should().Be("DELIVERED");
        finalShipment.PaymentStatus.Should().Be("COD_COLLECTED");
        finalShipment.DeliveredAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task FailedDelivery_Reattempt_And_RtoWorkflow_ShouldPreserveForwardHistory()
    {
        var anonClient = _factory.CreateClient();
        var env = await BootstrapTenantAsync(_factory, anonClient, requirePodOtp: false);

        var ownerClient = CreateAuthorizedClient(_factory, env.OwnerJwt);
        var originWhClient = CreateAuthorizedClient(_factory, env.OriginWhJwt);
        var destWhClient = CreateAuthorizedClient(_factory, env.DestWhJwt);
        var driverClient = CreateAuthorizedClient(_factory, env.DriverJwt);
        var deliveryClient = CreateAuthorizedClient(_factory, env.DeliveryAgentJwt);

        // Book -> Origin Receive -> Sort -> Manifest -> Close -> Dispatch -> Dest Receive
        var bookRes = await ownerClient.PostAsJsonAsync("/api/v1/shipments", new BookShipmentRequest(
            env.CustomerId, env.OriginBranch.Id, env.DestBranch.Id, env.ServiceTypeId,
            "Sender RTO", "+15550102", new AddressPayload("1 Origin Way", null, "Newark", "NJ", "07102", "US"),
            "Receiver Refusing", "+15550202", new AddressPayload("2 Dest Ave", null, "Boston", "MA", "02101", "US"),
            "CASH_ON_PICKUP", 0m,
            [new EstimatePackageInput("Parcel", 1, 1.5m, 10m, 10m, 10m)],
            RequiresPickup: false));
        var shipment = (await bookRes.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;

        (await originWhClient.PostAsJsonAsync("/api/v1/warehouse/receive-origin",
            new ReceiveOriginRequest(shipment.AwbNumber, env.OriginBranch.Id))).EnsureSuccessStatusCode();
        (await originWhClient.PostAsJsonAsync("/api/v1/warehouse/sort",
            new SortShipmentRequest(shipment.AwbNumber, env.OriginBranch.Id, "BOS_GROUND"))).EnsureSuccessStatusCode();

        var vehicle = (await (await ownerClient.PostAsJsonAsync("/api/v1/vehicles",
            new CreateVehicleRequest("NJ-VAN-02", "Van", 800m))).Content.ReadFromJsonAsync<VehicleDto>(JsonOptions))!;
        var driver = (await (await ownerClient.PostAsJsonAsync("/api/v1/drivers",
            new CreateDriverRequest("Driver Lee", "DL-5566", "+15556666", env.DriverUserId))).Content.ReadFromJsonAsync<DriverDto>(JsonOptions))!;

        var fwdManifest = (await (await ownerClient.PostAsJsonAsync("/api/v1/manifests",
            new CreateManifestRequest(env.OriginBranch.Id, env.DestBranch.Id))).Content.ReadFromJsonAsync<ManifestDto>(JsonOptions))!;
        (await ownerClient.PostAsJsonAsync($"/api/v1/manifests/{fwdManifest.Id}/items",
            new AddManifestItemRequest(AwbNumber: shipment.AwbNumber))).EnsureSuccessStatusCode();
        (await ownerClient.PostAsJsonAsync($"/api/v1/manifests/{fwdManifest.Id}/close",
            new CloseManifestRequest(vehicle.Id, driver.Id))).EnsureSuccessStatusCode();
        (await ownerClient.PostAsync($"/api/v1/manifests/{fwdManifest.Id}/dispatch", null)).EnsureSuccessStatusCode();
        (await driverClient.PostAsJsonAsync($"/api/v1/transit/manifests/{fwdManifest.Id}/events",
            new RecordTransitEventRequest("DEPARTED", null, "Linehaul Highway"))).EnsureSuccessStatusCode();
        (await destWhClient.PostAsJsonAsync($"/api/v1/manifests/{fwdManifest.Id}/receive",
            new ReceiveManifestRequest(env.DestBranch.Id, [shipment.AwbNumber]))).EnsureSuccessStatusCode();

        // Assign Delivery Agent
        (await ownerClient.PostAsJsonAsync("/api/v1/deliveries/assign",
            new AssignDeliveryRequest(shipment.Id, env.DeliveryAgentUserId))).EnsureSuccessStatusCode();

        // TEST-DEL-002: Missing FailureReasonCode rejected (400)
        var badFail = await deliveryClient.PostAsJsonAsync($"/api/v1/deliveries/{shipment.Id}/fail",
            new FailDeliveryRequest("", "Door locked"));
        badFail.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Fail Delivery #1 -> DELIVERY_FAILED
        var fail1 = await deliveryClient.PostAsJsonAsync($"/api/v1/deliveries/{shipment.Id}/fail",
            new FailDeliveryRequest("CUSTOMER_UNAVAILABLE", "Gate locked"));
        fail1.StatusCode.Should().Be(HttpStatusCode.OK);
        (await fail1.Content.ReadFromJsonAsync<DeliveryAssignmentDto>(JsonOptions))!.AttemptCount.Should().Be(1);

        // TEST-DEL-003: Reattempt -> OUT_FOR_DELIVERY
        var reattempt = await ownerClient.PostAsJsonAsync($"/api/v1/deliveries/{shipment.Id}/reattempt",
            new ReattemptDeliveryRequest(env.DeliveryAgentUserId, "Retry next morning"));
        reattempt.StatusCode.Should().Be(HttpStatusCode.OK);
        (await reattempt.Content.ReadFromJsonAsync<DeliveryAssignmentDto>(JsonOptions))!.CurrentStatus.Should().Be("OUT_FOR_DELIVERY");

        // Fail Delivery #2 -> Initiate RTO (TEST-RTO-001)
        (await deliveryClient.PostAsJsonAsync($"/api/v1/deliveries/{shipment.Id}/fail",
            new FailDeliveryRequest("CUSTOMER_REFUSED", "Refused parcel"))).EnsureSuccessStatusCode();

        var rtoInit = await ownerClient.PostAsJsonAsync($"/api/v1/deliveries/{shipment.Id}/rto",
            new InitiateRtoRequest("Customer refused twice; returning to origin"));
        rtoInit.StatusCode.Should().Be(HttpStatusCode.OK);
        (await rtoInit.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!.CurrentStatus.Should().Be("RETURN_INITIATED");

        // Return Manifest: Dest -> Origin
        var retManifest = (await (await ownerClient.PostAsJsonAsync("/api/v1/manifests",
            new CreateManifestRequest(env.DestBranch.Id, env.OriginBranch.Id, "RETURN"))).Content.ReadFromJsonAsync<ManifestDto>(JsonOptions))!;
        (await ownerClient.PostAsJsonAsync($"/api/v1/manifests/{retManifest.Id}/items",
            new AddManifestItemRequest(AwbNumber: shipment.AwbNumber))).EnsureSuccessStatusCode();
        (await ownerClient.PostAsJsonAsync($"/api/v1/manifests/{retManifest.Id}/close",
            new CloseManifestRequest(vehicle.Id, driver.Id))).EnsureSuccessStatusCode();
        (await ownerClient.PostAsync($"/api/v1/manifests/{retManifest.Id}/dispatch", null)).EnsureSuccessStatusCode();
        (await originWhClient.PostAsJsonAsync($"/api/v1/manifests/{retManifest.Id}/receive",
            new ReceiveManifestRequest(env.OriginBranch.Id, [shipment.AwbNumber]))).EnsureSuccessStatusCode();

        // BR-SHIP-010: RETURNED while keeping all forward tracking history intact
        var finalShipment = (await ownerClient.GetFromJsonAsync<ShipmentDto>($"/api/v1/shipments/{shipment.Id}", JsonOptions))!;
        finalShipment.CurrentStatus.Should().Be("RETURNED");
        finalShipment.Trackings.Select(t => t.Status).Should().ContainInOrder(
            "BOOKED",
            "ORIGIN_RECEIVED",
            "SORTED",
            "DISPATCHED",
            "IN_TRANSIT",
            "DESTINATION_RECEIVED",
            "OUT_FOR_DELIVERY",
            "DELIVERY_FAILED",
            "OUT_FOR_DELIVERY",
            "DELIVERY_FAILED",
            "RETURN_INITIATED",
            "RETURN_IN_TRANSIT",
            "RETURNED");
    }

    private async Task<TenantEnv> BootstrapTenantAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory,
        HttpClient anonClient,
        bool requirePodOtp)
    {
        var superToken = await LoginAsync(
            anonClient,
            ShipFlowWebApplicationFactory.SuperAdminEmail,
            ShipFlowWebApplicationFactory.SuperAdminPassword,
            "SuperAdmin");
        var superClient = CreateAuthorizedClient(factory, superToken.AccessToken);

        var ownerEmail = $"owner-{Guid.NewGuid():N}@e2e.example";
        var prefix = $"E{Random.Shared.Next(100, 999)}";
        var regRes = await anonClient.PostAsJsonAsync("/api/v1/auth/register-company", new RegisterCompanyRequest(
            "E2E Logistics Corp", "E2E Express", prefix, ownerEmail, "+15550000", "US", "USD",
            null, "GROWTH", "MONTHLY", "E2E Owner", "Owner#2026!",
            "Origin Hub", "ORG01", "Newark", "NJ", "07102"));
        regRes.EnsureSuccessStatusCode();
        var companyId = (await regRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("companyId").GetGuid();
        (await superClient.PostAsync($"/api/v1/platform/companies/{companyId}/approve", null)).EnsureSuccessStatusCode();

        var ownerSession = await LoginAsync(anonClient, ownerEmail, "Owner#2026!", "Admin");
        var ownerClient = CreateAuthorizedClient(factory, ownerSession.AccessToken);

        (await ownerClient.PutAsJsonAsync("/api/v1/companies/settings", new UpdateCompanySettingRequest(
            5000m, "Tax", 0m, 3, requirePodOtp, true, false, true, true))).EnsureSuccessStatusCode();

        var originBranch = (await ownerClient.GetFromJsonAsync<List<BranchDto>>("/api/v1/branches", JsonOptions))![0];
        var destBranch = (await (await ownerClient.PostAsJsonAsync("/api/v1/branches", new CreateBranchRequest(
            "DST01", "Boston Hub", "DESTINATION", "10 Dock Rd", "Boston", "MA", "02101", "DEFAULT", "America/New_York"))).Content.ReadFromJsonAsync<BranchDto>(JsonOptions))!;

        var service = (await (await ownerClient.PostAsJsonAsync("/api/v1/rates/service-types",
            new CreateServiceTypeRequest("EXP", "Express", null, 1, 2))).Content.ReadFromJsonAsync<ServiceTypeDto>(JsonOptions))!;
        (await ownerClient.PostAsJsonAsync("/api/v1/rates/rate-cards", new CreateRateCardRequest(
            service.Id, "DEFAULT", "DEFAULT", 0m, 0m, 0m, 0m, null,
            [new RateSlabInput(0m, 100m, 20m, 2m)]))).EnsureSuccessStatusCode();

        var customer = (await (await ownerClient.PostAsJsonAsync("/api/v1/customers", new CreateCustomerRequest(
            "C-E2E", "E2E Shipper", "ship@e2e.example", "+15558888", "RETAIL", null, false, 0m))).Content.ReadFromJsonAsync<CustomerDto>(JsonOptions))!;

        var originWhEmail = $"owh-{Guid.NewGuid():N}@e2e.example";
        await ownerClient.PostAsJsonAsync("/api/v1/users", new CreateUserRequest(
            originWhEmail, "Origin WH", null, "Pass#2026!", false, [originBranch.Id], ["Warehouse Staff"]));

        var destWhEmail = $"dwh-{Guid.NewGuid():N}@e2e.example";
        await ownerClient.PostAsJsonAsync("/api/v1/users", new CreateUserRequest(
            destWhEmail, "Dest WH", null, "Pass#2026!", false, [destBranch.Id], ["Warehouse Staff"]));

        var driverEmail = $"drv-{Guid.NewGuid():N}@e2e.example";
        var driverUser = (await (await ownerClient.PostAsJsonAsync("/api/v1/users", new CreateUserRequest(
            driverEmail, "Driver User", null, "Pass#2026!", true, [], ["Transport Driver"]))).Content.ReadFromJsonAsync<UserDto>(JsonOptions))!;

        var delEmail = $"del-{Guid.NewGuid():N}@e2e.example";
        var delUser = (await (await ownerClient.PostAsJsonAsync("/api/v1/users", new CreateUserRequest(
            delEmail, "Delivery Agent", null, "Pass#2026!", false, [destBranch.Id], ["Delivery Agent"]))).Content.ReadFromJsonAsync<UserDto>(JsonOptions))!;

        return new TenantEnv(
            ownerSession.AccessToken,
            (await LoginAsync(anonClient, originWhEmail, "Pass#2026!", "Admin")).AccessToken,
            (await LoginAsync(anonClient, destWhEmail, "Pass#2026!", "Admin")).AccessToken,
            (await LoginAsync(anonClient, driverEmail, "Pass#2026!", "Mobile")).AccessToken,
            (await LoginAsync(anonClient, delEmail, "Pass#2026!", "Mobile")).AccessToken,
            driverUser.Id,
            delUser.Id,
            originBranch,
            destBranch,
            service.Id,
            customer.Id);
    }

    private static async Task<AuthTokenResponse> LoginAsync(HttpClient client, string email, string password, string scope)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password, scope));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await res.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions))!;
    }

    private static HttpClient CreateAuthorizedClient(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory,
        string jwt)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        return client;
    }

    private sealed class CapturingSmsSender : ISmsSender
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public Task SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
        {
            Messages.Enqueue($"{phoneNumber}: {message}");
            return Task.CompletedTask;
        }
    }

    private sealed record TenantEnv(
        string OwnerJwt,
        string OriginWhJwt,
        string DestWhJwt,
        string DriverJwt,
        string DeliveryAgentJwt,
        Guid DriverUserId,
        Guid DeliveryAgentUserId,
        BranchDto OriginBranch,
        BranchDto DestBranch,
        Guid ServiceTypeId,
        Guid CustomerId);
}
