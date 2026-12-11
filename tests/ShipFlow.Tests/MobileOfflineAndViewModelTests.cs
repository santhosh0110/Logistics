using FluentAssertions;
using ShipFlow.Mobile.Core.LocalDb;
using ShipFlow.Mobile.Core.Models;
using ShipFlow.Mobile.Core.Services;
using ShipFlow.Mobile.Core.ViewModels;

namespace ShipFlow.Tests;

public sealed class MobileOfflineAndViewModelTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"shipflow-mob-test-{Guid.NewGuid():N}.db3");
    private MobileDatabase _database = null!;

    public async Task InitializeAsync()
    {
        _database = new MobileDatabase(_dbPath);
        await _database.InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        await _database.DisposeAsync();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    [Fact]
    public async Task ExecuteOrEnqueue_WhenOffline_PreservesPendingStatusInSqlite_NeverMarksSyncedPrematurely()
    {
        var tokenStore = new InMemoryTokenStore();
        var connectivity = new FakeConnectivityService { IsOnline = false };
        var apiClient = new FakeMobileApiClient();
        var engine = new OfflineSyncEngine(_database, apiClient, connectivity, tokenStore);

        var outcome = await engine.ExecuteOrEnqueueAsync(
            "PICKUP_CONFIRM",
            "SF00001001",
            new PickupConfirmSyncPayload(Guid.NewGuid(), "Parcel collected offline"));

        outcome.WasSyncedImmediately.Should().BeFalse();
        outcome.ResultingStatus.Should().Be(OfflineSyncStatus.PENDING);

        var queue = await _database.GetAllQueueItemsAsync();
        queue.Should().HaveCount(1);
        queue[0].AwbNumber.Should().Be("SF00001001");
        queue[0].SyncStatus.Should().Be(OfflineSyncStatus.PENDING);

        var history = await _database.GetSyncHistoryAsync();
        history.Should().BeEmpty();
    }

    [Fact]
    public async Task SyncPendingQueue_HandlesSyncedDuplicateAndConflictResponses()
    {
        var tokenStore = new InMemoryTokenStore();
        var connectivity = new FakeConnectivityService { IsOnline = false };
        var apiClient = new FakeMobileApiClient();
        var engine = new OfflineSyncEngine(_database, apiClient, connectivity, tokenStore);

        var op1 = await engine.ExecuteOrEnqueueAsync("PICKUP_CONFIRM", "SF1", new PickupConfirmSyncPayload(Guid.NewGuid(), null));
        var op2 = await engine.ExecuteOrEnqueueAsync("ORIGIN_RECEIVE", "SF2", new OriginReceiveSyncPayload(Guid.NewGuid(), "GOOD", null, false));
        var op3 = await engine.ExecuteOrEnqueueAsync("DELIVERY_FAIL", "SF3", new DeliveryFailSyncPayload(Guid.NewGuid(), "WRONG_ADDRESS", null, null));

        connectivity.SetOnline(true);
        apiClient.SyncResponder = batch => new MobileSyncBatchResponse(
            [
                new MobileSyncOperationResult(op1.ClientOperationId, "PICKUP_CONFIRM", "SYNCED", "Synchronized."),
                new MobileSyncOperationResult(op2.ClientOperationId, "ORIGIN_RECEIVE", "DUPLICATE", "Already processed."),
                new MobileSyncOperationResult(op3.ClientOperationId, "DELIVERY_FAIL", "CONFLICT", "Shipment is already DELIVERED.")
            ],
            DateTime.UtcNow);

        var result = await engine.SyncPendingQueueAsync();

        result.SyncedCount.Should().Be(1);
        result.DuplicateCount.Should().Be(1);
        result.ConflictCount.Should().Be(1);

        var remaining = await _database.GetAllQueueItemsAsync();
        remaining.Should().HaveCount(1);
        remaining[0].ClientOperationId.Should().Be(op3.ClientOperationId);
        remaining[0].SyncStatus.Should().Be(OfflineSyncStatus.CONFLICT);
        remaining[0].ErrorMessage.Should().Contain("DELIVERED");

        var history = await _database.GetSyncHistoryAsync();
        history.Should().HaveCount(2);
    }

    [Fact]
    public async Task PodViewModel_RequiresOtpWhenConfigured_AndQueuesDeliveryOffline()
    {
        var tokenStore = new InMemoryTokenStore();
        var connectivity = new FakeConnectivityService { IsOnline = false };
        var apiClient = new FakeMobileApiClient();
        var engine = new OfflineSyncEngine(_database, apiClient, connectivity, tokenStore);
        var nav = new FakeNavigationService();
        var vm = new PodViewModel(engine, new FakeDeviceService(), nav);

        var delivery = new DeliveryAssignmentDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "SF99001122",
            Guid.NewGuid(),
            Guid.NewGuid(),
            "OUT_FOR_DELIVERY",
            1,
            RequiresOtp: true,
            DateTime.UtcNow);

        vm.Initialize(delivery);
        vm.ReceiverName = "Alice";
        await vm.ProceedToSignatureCommand.ExecuteAsync(null);
        vm.ErrorMessage.Should().Contain("OTP");

        vm.OtpCode = "482910";
        await vm.ProceedToSignatureCommand.ExecuteAsync(null);
        vm.ErrorMessage.Should().BeNull();
        nav.LastRoute.Should().Be("pod-signature");

        await vm.CompletePodCommand.ExecuteAsync(null);
        var queued = await _database.GetAllQueueItemsAsync();
        queued.Should().ContainSingle(q => q.OperationType == "DELIVERY_COMPLETE" && q.AwbNumber == "SF99001122");
        nav.LastRoute.Should().Be("//dashboard");
    }

    [Fact]
    public async Task MobileLocalizationAndProfilePreferences_SupportRtlImperialTimezoneAndRemoteSync()
    {
        var localization = new MobileLocalizationService();
        localization.IsRtl.Should().BeFalse();
        localization.FormatWeight(10m).Should().Be("10.000 kg");

        localization.Language = "ar";
        localization.UnitSystem = "IMPERIAL";
        localization.TimeZoneId = "Asia/Dubai";
        localization.IsDarkTheme = true;

        localization.IsRtl.Should().BeTrue();
        localization.Translate("Scanner").Should().Be("ماسح الباركود");
        localization.FormatWeight(10m).Should().Contain("lb");
        localization.FormatTimestamp(new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc)).Should().Contain("2026-12-11");

        var tokenStore = new InMemoryTokenStore();
        var connectivity = new FakeConnectivityService { IsOnline = true };
        var apiClient = new FakeMobileApiClient();
        var engine = new OfflineSyncEngine(_database, apiClient, connectivity, tokenStore);
        var nav = new FakeNavigationService();

        var initialUser = new UserProfileDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "GLB",
            "Global Cargo",
            "courier@global.test",
            "Courier One",
            "TENANT",
            "Mobile",
            false,
            [new BranchSummaryDto(Guid.NewGuid(), "DXB", "Dubai Hub", "ORIGIN")],
            ["COURIER"],
            ["mobile.access"],
            "en",
            "METRIC",
            "UTC");
        await tokenStore.SaveBootstrapMetadataAsync(
            initialUser,
            new CompanySettingDto(5000m, "VAT", 5m, 3, true, true, false, true, true));

        var vm = new ProfileSettingsViewModel(tokenStore, apiClient, engine, nav, localization);
        await vm.LoadCommand.ExecuteAsync(null);

        vm.SelectedLanguage = "ar";
        vm.SelectedUnitSystem = "IMPERIAL";
        vm.SelectedTimeZoneId = "Asia/Dubai";
        vm.IsDarkTheme = true;

        await vm.SaveSettingsCommand.ExecuteAsync(null);

        localization.IsRtl.Should().BeTrue();
        localization.UnitSystem.Should().Be("IMPERIAL");
        localization.IsDarkTheme.Should().BeTrue();
        apiClient.LastPreferencesUpdate.Should().NotBeNull();
        apiClient.LastPreferencesUpdate!.PreferredLanguage.Should().Be("ar");
        apiClient.LastPreferencesUpdate.PreferredUnitSystem.Should().Be("IMPERIAL");
        apiClient.LastPreferencesUpdate.PreferredTimeZoneId.Should().Be("Asia/Dubai");
        vm.StatusMessage.Should().Contain("synced");

        connectivity.SetOnline(false);
        var whVm = new WarehouseOperationsViewModel(engine, apiClient, tokenStore)
        {
            AwbNumber = "sf99008877",
            CustomsAction = "CLEARANCE",
            Notes = "Heathrow port gate"
        };
        await whVm.RecordCustomsScanCommand.ExecuteAsync(null);
        var customQueued = await _database.GetAllQueueItemsAsync();
        customQueued.Should().ContainSingle(q => q.OperationType == "CUSTOMS_SCAN" && q.AwbNumber == "sf99008877");
        customQueued.Single(q => q.OperationType == "CUSTOMS_SCAN").PayloadJson.Should().Contain("CLEARANCE");
    }

    private sealed class InMemoryTokenStore : ISecureTokenStore
    {
        private string? _access = "token";
        private string? _refresh = "refresh";
        private string _baseUrl = "http://localhost:5000";
        private Guid? _branchId = Guid.NewGuid();
        private UserProfileDto? _user;
        private CompanySettingDto? _settings;

        public Task<string?> GetAccessTokenAsync() => Task.FromResult(_access);
        public Task<string?> GetRefreshTokenAsync() => Task.FromResult(_refresh);
        public Task SaveSessionAsync(AuthTokenResponse session) { _access = session.AccessToken; _refresh = session.RefreshToken; _user = session.User; return Task.CompletedTask; }
        public Task<UserProfileDto?> GetCachedUserAsync() => Task.FromResult(_user);
        public Task<CompanySettingDto?> GetCachedSettingsAsync() => Task.FromResult(_settings);
        public Task SaveBootstrapMetadataAsync(UserProfileDto user, CompanySettingDto settings) { _user = user; _settings = settings; return Task.CompletedTask; }
        public Task<Guid?> GetActiveBranchIdAsync() => Task.FromResult(_branchId);
        public Task SetActiveBranchIdAsync(Guid branchId) { _branchId = branchId; return Task.CompletedTask; }
        public Task<string> GetBaseUrlAsync() => Task.FromResult(_baseUrl);
        public Task SetBaseUrlAsync(string baseUrl) { _baseUrl = baseUrl; return Task.CompletedTask; }
        public Task ClearSessionAsync() { _access = null; _refresh = null; return Task.CompletedTask; }
    }

    private sealed class FakeConnectivityService : IConnectivityService
    {
        public bool IsOnline { get; set; }
        public event EventHandler<bool>? ConnectivityChanged;
        public void SetOnline(bool value) { IsOnline = value; ConnectivityChanged?.Invoke(this, value); }
    }

    private sealed class FakeNavigationService : INavigationService
    {
        public string? LastRoute { get; private set; }
        public Task GoToAsync(string route, IDictionary<string, object>? parameters = null) { LastRoute = route; return Task.CompletedTask; }
        public Task GoBackAsync() => Task.CompletedTask;
    }

    private sealed class FakeDeviceService : IDeviceCapabilityService
    {
        public Task<bool> EnsureCameraPermissionAsync() => Task.FromResult(true);
        public Task<string?> CapturePhotoFilePathAsync() => Task.FromResult<string?>("photo.jpg");
        public Task<(decimal? Latitude, decimal? Longitude)> TryGetCurrentGpsAsync() => Task.FromResult<(decimal?, decimal?)>((12.9716m, 77.5946m));
        public Task OpenMapsAsync(string addressOrQuery) => Task.CompletedTask;
        public Task OpenDialerAsync(string phoneNumber) => Task.CompletedTask;
    }

    private sealed class FakeMobileApiClient : IMobileApiClient
    {
        public Func<MobileSyncBatchRequest, MobileSyncBatchResponse>? SyncResponder { get; set; }

        public Task<MobileSyncBatchResponse> SyncBatchAsync(MobileSyncBatchRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(SyncResponder!(request));

        public Task<AuthTokenResponse> LoginAsync(string email, string password, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task LogoutAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<MobileBootstrapDto> GetBootstrapAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<BagDto>> GetBagsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<BagDto>>([]);
        public Task<BagDto> CreateBagAsync(CreateBagRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task RemoveShipmentFromBagAsync(Guid bagId, Guid shipmentId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<ManifestDto>> GetManifestsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ManifestDto>>([]);
        public Task<ManifestDto> AddManifestItemAsync(Guid manifestId, AddManifestItemRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<ManifestDto> CloseManifestAsync(Guid manifestId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<ManifestDto> DispatchManifestAsync(Guid manifestId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<WarehouseScanResultDto> ReceiveDestinationAsync(ReceiveDestinationRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public UpdateUserPreferencesRequest? LastPreferencesUpdate { get; private set; }
        public Task RecordTransitEventAsync(Guid manifestId, RecordTransitEventRequest request, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<PodMediaUploadResultDto> UploadPodMediaAsync(Guid shipmentId, Stream fileStream, string fileName, CancellationToken cancellationToken = default) => throw new NotImplementedException();

        public Task<UserProfileDto> UpdatePreferencesAsync(UpdateUserPreferencesRequest request, CancellationToken cancellationToken = default)
        {
            LastPreferencesUpdate = request;
            return Task.FromResult(new UserProfileDto(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "GLB",
                "Global Cargo",
                "courier@global.test",
                "Courier One",
                "TENANT",
                "Mobile",
                false,
                [],
                ["COURIER"],
                ["mobile.access"],
                request.PreferredLanguage,
                request.PreferredUnitSystem,
                request.PreferredTimeZoneId));
        }
    }
}
