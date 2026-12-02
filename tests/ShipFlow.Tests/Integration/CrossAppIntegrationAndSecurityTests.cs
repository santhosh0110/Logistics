using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using ShipFlow.Application.Customers;
using ShipFlow.Application.Organization;
using ShipFlow.Application.Pickup;
using ShipFlow.Application.Rating;
using ShipFlow.Application.Security;
using ShipFlow.Application.Shipments;
using ShipFlow.Domain.Constants;
using ShipFlow.Mobile.Core.LocalDb;
using ShipFlow.Mobile.Core.Models;
using ShipFlow.Mobile.Core.Services;

namespace ShipFlow.Tests.Integration;

public sealed class CrossAppIntegrationAndSecurityTests : IClassFixture<ShipFlowWebApplicationFactory>
{
    private readonly ShipFlowWebApplicationFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public CrossAppIntegrationAndSecurityTests(ShipFlowWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task MobileClient_And_OfflineSyncEngine_EndToEnd_AgainstLiveApi_ShouldSyncAndDeduplicate()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"shipflow-crossapp-{Guid.NewGuid():N}.db3");
        var mobileDb = new MobileDatabase(dbPath);
        await mobileDb.InitializeAsync();

        try
        {
            var apiHttp = _factory.CreateClient();
            var superToken = await LoginRawAsync(apiHttp, ShipFlowWebApplicationFactory.SuperAdminEmail, ShipFlowWebApplicationFactory.SuperAdminPassword, "SuperAdmin");
            var superClient = CreateAuthorizedClient(superToken.AccessToken);

            var ownerEmail = $"owner-{Guid.NewGuid():N}@crossapp.example";
            var regRes = await apiHttp.PostAsJsonAsync("/api/v1/auth/register-company", new RegisterCompanyRequest(
                "CrossApp Logistics", "CrossApp", $"CA{Random.Shared.Next(10, 99)}",
                ownerEmail, "+15557000", "US", "USD", null, "GROWTH", "MONTHLY",
                "Cross Owner", "Owner#2026!", "Origin Hub", "ORG01", "Austin", "TX", "78701"));
            regRes.EnsureSuccessStatusCode();
            var companyId = (await regRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("companyId").GetGuid();
            (await superClient.PostAsync($"/api/v1/platform/companies/{companyId}/approve", null)).EnsureSuccessStatusCode();

            var ownerSession = await LoginRawAsync(apiHttp, ownerEmail, "Owner#2026!", "Admin");
            var ownerClient = CreateAuthorizedClient(ownerSession.AccessToken);

            var originBranch = (await ownerClient.GetFromJsonAsync<List<ShipFlow.Application.Organization.BranchDto>>("/api/v1/branches", JsonOptions))![0];
            var destBranch = (await (await ownerClient.PostAsJsonAsync("/api/v1/branches", new CreateBranchRequest(
                "DAL01", "Dallas Hub", "DESTINATION", "100 Main", "Dallas", "TX", "75201", "DEFAULT", "America/Chicago"))).Content.ReadFromJsonAsync<ShipFlow.Application.Organization.BranchDto>(JsonOptions))!;

            var service = (await (await ownerClient.PostAsJsonAsync("/api/v1/rates/service-types",
                new CreateServiceTypeRequest("STD", "Standard", null, 2, 4))).Content.ReadFromJsonAsync<ServiceTypeDto>(JsonOptions))!;
            (await ownerClient.PostAsJsonAsync("/api/v1/rates/rate-cards", new CreateRateCardRequest(
                service.Id, "DEFAULT", "DEFAULT", 0m, 0m, 1m, 1m, null,
                [new RateSlabInput(0m, 50m, 25m, 1m)]))).EnsureSuccessStatusCode();

            var customer = (await (await ownerClient.PostAsJsonAsync("/api/v1/customers", new CreateCustomerRequest(
                "CUST-CA", "Cross Client", "client@cross.example", "+15557100", "RETAIL", null, false, 0m))).Content.ReadFromJsonAsync<CustomerDto>(JsonOptions))!;

            var courierEmail = $"courier-{Guid.NewGuid():N}@crossapp.example";
            var courierUser = (await (await ownerClient.PostAsJsonAsync("/api/v1/users", new CreateUserRequest(
                courierEmail, "Field Courier", "+15557200", "Courier#2026!", false, [originBranch.Id], [SystemRoleTemplates.DeliveryAgent, SystemRoleTemplates.PickupAgent]))).Content.ReadFromJsonAsync<ShipFlow.Application.Organization.UserDto>(JsonOptions))!;

            var bookRes = await ownerClient.PostAsJsonAsync("/api/v1/shipments", new BookShipmentRequest(
                customer.Id, originBranch.Id, destBranch.Id, service.Id,
                "Cross Sender", "+15557100", new AddressPayload("1 Congress Ave", null, "Austin", "TX", "78701", "US"),
                "Dallas Receiver", "+15557101", new AddressPayload("2 Elm St", null, "Dallas", "TX", "75201", "US"),
                "CASH_ON_PICKUP", 0m, [new EstimatePackageInput("Parcel", 1, 2m, 10m, 10m, 10m)], RequiresPickup: true));
            bookRes.EnsureSuccessStatusCode();
            var booked = (await bookRes.Content.ReadFromJsonAsync<ShipmentDto>(JsonOptions))!;

            var pickupsPage = (await ownerClient.GetFromJsonAsync<ShipFlow.Application.Common.Models.PagedResult<ShipFlow.Application.Pickup.PickupDto>>("/api/v1/pickups?page=1&pageSize=20", JsonOptions))!;
            var pickup = pickupsPage.Items.First(p => p.ShipmentId == booked.Id);
            (await ownerClient.PostAsJsonAsync($"/api/v1/pickups/{pickup.Id}/assign", new AssignPickupRequest(courierUser.Id))).EnsureSuccessStatusCode();

            // Wire real MobileApiClient + OfflineSyncEngine against WebApplicationFactory HttpClient
            var tokenStore = new InMemoryMobileTokenStore();
            var connectivity = new MutableConnectivityService { IsOnline = true };
            var mobileApiClient = new MobileApiClient(_factory.CreateClient(), tokenStore);
            var syncEngine = new OfflineSyncEngine(mobileDb, mobileApiClient, connectivity, tokenStore);

            var mobileLogin = await mobileApiClient.LoginAsync(courierEmail, "Courier#2026!");
            mobileLogin.User.PortalScope.Should().Be("Mobile");

            var bootstrap = await syncEngine.RefreshBootstrapAsync();
            bootstrap.Should().NotBeNull();
            bootstrap!.AssignedPickups.Should().Contain(p => p.Id == pickup.Id);

            // Disconnect offline -> perform PICKUP_CONFIRM -> verify SQLite queue stays PENDING
            connectivity.IsOnline = false;
            var offlineOutcome = await syncEngine.ExecuteOrEnqueueAsync(
                "PICKUP_CONFIRM",
                booked.AwbNumber,
                new PickupConfirmSyncPayload(pickup.Id, "Collected offline on device"));

            offlineOutcome.WasSyncedImmediately.Should().BeFalse();
            offlineOutcome.ResultingStatus.Should().Be(OfflineSyncStatus.PENDING);

            // Reconnect -> SyncPendingQueueAsync -> verify server state becomes PICKED_UP
            connectivity.IsOnline = true;
            var syncResult = await syncEngine.SyncPendingQueueAsync();
            syncResult.SyncedCount.Should().Be(1);
            syncResult.ConflictCount.Should().Be(0);

            var updatedShipment = (await ownerClient.GetFromJsonAsync<ShipmentDto>($"/api/v1/shipments/{booked.Id}", JsonOptions))!;
            updatedShipment.CurrentStatus.Should().Be("PICKED_UP");

            // Duplicate idempotency replay via same ClientOperationId -> server returns DUPLICATE
            var replayResp = await mobileApiClient.SyncBatchAsync(new MobileSyncBatchRequest(
            [
                new MobileSyncOperationItem(
                    offlineOutcome.ClientOperationId,
                    "PICKUP_CONFIRM",
                    booked.AwbNumber,
                    JsonSerializer.Serialize(new PickupConfirmSyncPayload(pickup.Id, "Retry"), new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                    DateTime.UtcNow)
            ]));
            replayResp.Results.Should().ContainSingle(r => r.SyncStatus == "DUPLICATE");
        }
        finally
        {
            await mobileDb.DisposeAsync();
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task SecurityHardening_BlocksCrossTenantHeaderSpoofing_AndRejectsInvalidPodUpload()
    {
        var anonClient = _factory.CreateClient();
        var superToken = await LoginRawAsync(anonClient, ShipFlowWebApplicationFactory.SuperAdminEmail, ShipFlowWebApplicationFactory.SuperAdminPassword, "SuperAdmin");
        var superClient = CreateAuthorizedClient(superToken.AccessToken);

        async Task<(Guid CompanyId, HttpClient Client)> OnboardTenantAsync(string codePrefix, string email)
        {
            var reg = await anonClient.PostAsJsonAsync("/api/v1/auth/register-company", new RegisterCompanyRequest(
                $"{codePrefix} Freight", codePrefix, codePrefix, email, "+15558000", "US", "USD", null, "STARTER", "MONTHLY",
                "Owner", "Owner#2026!", "HQ", "HQ01", "Denver", "CO", "80201"));
            reg.EnsureSuccessStatusCode();
            var id = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("companyId").GetGuid();
            (await superClient.PostAsync($"/api/v1/platform/companies/{id}/approve", null)).EnsureSuccessStatusCode();
            var tok = await LoginRawAsync(anonClient, email, "Owner#2026!", "Admin");
            return (id, CreateAuthorizedClient(tok.AccessToken));
        }

        var (companyAId, clientA) = await OnboardTenantAsync($"A{Random.Shared.Next(10, 99)}", $"a-{Guid.NewGuid():N}@sec.example");
        var (_, clientB) = await OnboardTenantAsync($"B{Random.Shared.Next(10, 99)}", $"b-{Guid.NewGuid():N}@sec.example");

        // Reject invalid executable file extension on POD upload (NFR-SEC-004)
        using var form = new MultipartFormDataContent();
        using var bytes = new ByteArrayContent(Encoding.UTF8.GetBytes("MZ-fake-exe"));
        form.Add(bytes, "file", "malware.exe");
        var uploadRes = await clientA.PostAsync($"/api/v1/proof-of-delivery/{Guid.NewGuid()}/media", form);
        uploadRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Tenant B tries to read Tenant A data even with spoofed CompanyId header (TEST-TEN-001)
        using var spoofedReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/shipments?page=1&pageSize=20");
        spoofedReq.Headers.Add("X-Company-Id", companyAId.ToString());
        var listRes = await clientB.SendAsync(spoofedReq);
        listRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var paged = (await listRes.Content.ReadFromJsonAsync<ShipFlow.Application.Common.Models.PagedResult<ShipmentDto>>(JsonOptions))!;
        paged.Items.Should().BeEmpty();
    }

    private HttpClient CreateAuthorizedClient(string accessToken)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private static async Task<ShipFlow.Application.Security.AuthTokenResponse> LoginRawAsync(
        HttpClient client,
        string email,
        string password,
        string portalScope)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/login",
            new ShipFlow.Application.Security.LoginRequest(email, password, portalScope));
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<ShipFlow.Application.Security.AuthTokenResponse>(JsonOptions))!;
    }

    private sealed class MutableConnectivityService : IConnectivityService
    {
        private bool _isOnline = true;
        public bool IsOnline
        {
            get => _isOnline;
            set
            {
                _isOnline = value;
                ConnectivityChanged?.Invoke(this, value);
            }
        }
        public event EventHandler<bool>? ConnectivityChanged;
    }

    private sealed class InMemoryMobileTokenStore : ISecureTokenStore
    {
        private string? _access;
        private string? _refresh;
        private ShipFlow.Mobile.Core.Models.UserProfileDto? _user;
        private ShipFlow.Mobile.Core.Models.CompanySettingDto? _settings;
        private Guid? _branchId;
        private string _baseUrl = "";

        public Task<string?> GetAccessTokenAsync() => Task.FromResult(_access);
        public Task<string?> GetRefreshTokenAsync() => Task.FromResult(_refresh);
        public Task SaveSessionAsync(ShipFlow.Mobile.Core.Models.AuthTokenResponse session)
        {
            _access = session.AccessToken;
            _refresh = session.RefreshToken;
            _user = session.User;
            if (session.User.Branches.Count > 0 && _branchId is null) _branchId = session.User.Branches[0].Id;
            return Task.CompletedTask;
        }
        public Task<ShipFlow.Mobile.Core.Models.UserProfileDto?> GetCachedUserAsync() => Task.FromResult(_user);
        public Task<ShipFlow.Mobile.Core.Models.CompanySettingDto?> GetCachedSettingsAsync() => Task.FromResult(_settings);
        public Task SaveBootstrapMetadataAsync(ShipFlow.Mobile.Core.Models.UserProfileDto user, ShipFlow.Mobile.Core.Models.CompanySettingDto settings) { _user = user; _settings = settings; return Task.CompletedTask; }
        public Task<Guid?> GetActiveBranchIdAsync() => Task.FromResult(_branchId);
        public Task SetActiveBranchIdAsync(Guid branchId) { _branchId = branchId; return Task.CompletedTask; }
        public Task<string> GetBaseUrlAsync() => Task.FromResult(_baseUrl);
        public Task SetBaseUrlAsync(string baseUrl) { _baseUrl = baseUrl; return Task.CompletedTask; }
        public Task ClearSessionAsync() { _access = null; _refresh = null; return Task.CompletedTask; }
    }
}
