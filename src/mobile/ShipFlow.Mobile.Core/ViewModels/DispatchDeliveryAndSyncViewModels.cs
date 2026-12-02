using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShipFlow.Mobile.Core.LocalDb;
using ShipFlow.Mobile.Core.Models;
using ShipFlow.Mobile.Core.Services;

namespace ShipFlow.Mobile.Core.ViewModels;

public sealed partial class ManifestAndDispatchViewModel : BaseViewModel
{
    private readonly IMobileApiClient _apiClient;
    private readonly OfflineSyncEngine _syncEngine;
    private readonly ISecureTokenStore _tokenStore;
    private readonly IDeviceCapabilityService _deviceService;

    public ObservableCollection<ManifestDto> Manifests { get; } = [];

    [ObservableProperty]
    private ManifestDto? _selectedManifest;

    [ObservableProperty]
    private string _scanBagOrAwb = string.Empty;

    [ObservableProperty]
    private string _checkpointLocation = string.Empty;

    [ObservableProperty]
    private string _eventType = "CHECKPOINT";

    [ObservableProperty]
    private string _remarks = string.Empty;

    public IReadOnlyList<string> TransitEventTypes { get; } = ["CHECKPOINT", "DEPARTED_HUB", "ARRIVED_HUB", "DELAY"];

    public ManifestAndDispatchViewModel(
        IMobileApiClient apiClient,
        OfflineSyncEngine syncEngine,
        ISecureTokenStore tokenStore,
        IDeviceCapabilityService deviceService)
    {
        _apiClient = apiClient;
        _syncEngine = syncEngine;
        _tokenStore = tokenStore;
        _deviceService = deviceService;
        Title = "Manifest & Dispatch";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            Manifests.Clear();
            var list = await _apiClient.GetManifestsAsync();
            foreach (var m in list) Manifests.Add(m);
            SelectedManifest ??= Manifests.FirstOrDefault();
        }
        catch
        {
            Manifests.Clear();
            foreach (var t in await _syncEngine.GetCachedTripsAsync()) Manifests.Add(t);
            SelectedManifest ??= Manifests.FirstOrDefault();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task AddItemToManifestAsync()
    {
        if (SelectedManifest is null || string.IsNullOrWhiteSpace(ScanBagOrAwb))
        {
            ErrorMessage = "Select manifest and enter Bag ID/code or AWB.";
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var raw = ScanBagOrAwb.Trim();
            var req = Guid.TryParse(raw, out var bagGuid)
                ? new AddManifestItemRequest(BagId: bagGuid, AwbNumber: null)
                : new AddManifestItemRequest(BagId: null, AwbNumber: raw);

            var updated = await _apiClient.AddManifestItemAsync(SelectedManifest.Id, req);
            SelectedManifest = updated;
            ScanBagOrAwb = string.Empty;
            StatusMessage = $"Manifest {updated.ManifestNumber} now has {updated.ItemCount} items.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task CloseManifestAsync()
    {
        if (SelectedManifest is null) return;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var updated = await _apiClient.CloseManifestAsync(SelectedManifest.Id);
            SelectedManifest = updated;
            StatusMessage = $"Manifest {updated.ManifestNumber} closed.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task DispatchManifestAsync()
    {
        if (SelectedManifest is null) return;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var updated = await _apiClient.DispatchManifestAsync(SelectedManifest.Id);
            SelectedManifest = updated;
            StatusMessage = $"Manifest {updated.ManifestNumber} dispatched.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task LogTransitCheckpointAsync()
    {
        if (SelectedManifest is null || string.IsNullOrWhiteSpace(CheckpointLocation))
        {
            ErrorMessage = "Select a manifest and enter checkpoint location.";
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var branchId = await _tokenStore.GetActiveBranchIdAsync();
            var (lat, lon) = await _deviceService.TryGetCurrentGpsAsync();
            await _apiClient.RecordTransitEventAsync(
                SelectedManifest.Id,
                new RecordTransitEventRequest(
                    EventType,
                    branchId,
                    CheckpointLocation.Trim(),
                    lat,
                    lon,
                    string.IsNullOrWhiteSpace(Remarks) ? null : Remarks.Trim()));
            StatusMessage = $"Recorded {EventType} at {CheckpointLocation}.";
            CheckpointLocation = string.Empty;
            Remarks = string.Empty;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed partial class DeliveriesViewModel : BaseViewModel
{
    private readonly OfflineSyncEngine _syncEngine;
    private readonly INavigationService _navigation;

    public ObservableCollection<DeliveryAssignmentDto> Deliveries { get; } = [];

    public DeliveriesViewModel(OfflineSyncEngine syncEngine, INavigationService navigation)
    {
        _syncEngine = syncEngine;
        _navigation = navigation;
        Title = "Assigned Deliveries";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            await _syncEngine.RefreshBootstrapAsync();
        }
        catch
        {
            // Keep cached deliveries offline.
        }

        try
        {
            Deliveries.Clear();
            foreach (var d in await _syncEngine.GetCachedDeliveriesAsync()) Deliveries.Add(d);
            PendingSyncCount = await _syncEngine.GetPendingCountAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public Task OpenDeliveryAsync(DeliveryAssignmentDto item)
        => _navigation.GoToAsync("delivery-details", new Dictionary<string, object> { ["Delivery"] = item });
}

public sealed partial class DeliveryDetailsViewModel : BaseViewModel
{
    private readonly IDeviceCapabilityService _deviceService;
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private DeliveryAssignmentDto? _delivery;

    [ObservableProperty]
    private string _destinationQuery = string.Empty;

    [ObservableProperty]
    private string _receiverPhone = string.Empty;

    public DeliveryDetailsViewModel(IDeviceCapabilityService deviceService, INavigationService navigation)
    {
        _deviceService = deviceService;
        _navigation = navigation;
        Title = "Delivery Details";
    }

    public void Initialize(DeliveryAssignmentDto item)
    {
        Delivery = item;
        DestinationQuery = item.AwbNumber;
    }

    [RelayCommand]
    public Task NavigateMapAsync() => _deviceService.OpenMapsAsync(DestinationQuery);

    [RelayCommand]
    public Task CallReceiverAsync() => string.IsNullOrWhiteSpace(ReceiverPhone)
        ? Task.CompletedTask
        : _deviceService.OpenDialerAsync(ReceiverPhone);

    [RelayCommand]
    public Task StartPodAsync() => Delivery is null
        ? Task.CompletedTask
        : _navigation.GoToAsync("pod-otp", new Dictionary<string, object> { ["Delivery"] = Delivery });

    [RelayCommand]
    public Task MarkFailedAsync() => Delivery is null
        ? Task.CompletedTask
        : _navigation.GoToAsync("failed-delivery", new Dictionary<string, object> { ["Delivery"] = Delivery });
}

public sealed partial class PodViewModel : BaseViewModel
{
    private readonly OfflineSyncEngine _syncEngine;
    private readonly IDeviceCapabilityService _deviceService;
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private DeliveryAssignmentDto? _delivery;

    [ObservableProperty]
    private string _receiverName = string.Empty;

    [ObservableProperty]
    private string _otpCode = string.Empty;

    [ObservableProperty]
    private string _signaturePath = string.Empty;

    [ObservableProperty]
    private string _photoPath = string.Empty;

    [ObservableProperty]
    private string _codAmountText = "0";

    [ObservableProperty]
    private string _codMethod = "CASH";

    public IReadOnlyList<string> CodMethods { get; } = ["CASH", "UPI", "CARD"];

    public PodViewModel(
        OfflineSyncEngine syncEngine,
        IDeviceCapabilityService deviceService,
        INavigationService navigation)
    {
        _syncEngine = syncEngine;
        _deviceService = deviceService;
        _navigation = navigation;
        Title = "Proof of Delivery";
    }

    public void Initialize(DeliveryAssignmentDto delivery)
    {
        Delivery = delivery;
        ErrorMessage = null;
        StatusMessage = null;
    }

    [RelayCommand]
    public Task ProceedToSignatureAsync()
    {
        if (string.IsNullOrWhiteSpace(ReceiverName))
        {
            ErrorMessage = "Receiver name is required.";
            return Task.CompletedTask;
        }

        if (Delivery?.RequiresOtp == true && string.IsNullOrWhiteSpace(OtpCode))
        {
            ErrorMessage = "Delivery OTP is required for this shipment.";
            return Task.CompletedTask;
        }

        ErrorMessage = null;
        return _navigation.GoToAsync("pod-signature");
    }

    [RelayCommand]
    public Task SaveSignatureAndContinueAsync()
    {
        if (string.IsNullOrWhiteSpace(SignaturePath))
        {
            SignaturePath = $"mobile/sig-{Delivery?.AwbNumber ?? "pod"}-{DateTime.UtcNow:yyyyMMddHHmmss}.svg";
        }

        return _navigation.GoToAsync("pod-photo");
    }

    [RelayCommand]
    public async Task CapturePhotoAsync()
    {
        var path = await _deviceService.CapturePhotoFilePathAsync();
        if (!string.IsNullOrWhiteSpace(path))
        {
            PhotoPath = path;
            StatusMessage = "POD photo captured locally.";
        }
    }

    [RelayCommand]
    public async Task CompletePodAsync()
    {
        if (Delivery is null) return;
        ErrorMessage = null;
        IsBusy = true;
        try
        {
            var (lat, lon) = await _deviceService.TryGetCurrentGpsAsync();
            decimal? codAmt = decimal.TryParse(CodAmountText, out var parsed) && parsed > 0 ? parsed : null;

            var pod = new CompletePodRequest(
                ReceiverName: ReceiverName.Trim(),
                OtpCode: string.IsNullOrWhiteSpace(OtpCode) ? null : OtpCode.Trim(),
                SignaturePath: string.IsNullOrWhiteSpace(SignaturePath) ? null : SignaturePath,
                PhotoPath: string.IsNullOrWhiteSpace(PhotoPath) ? "mobile/photo-verified.jpg" : PhotoPath,
                Latitude: lat,
                Longitude: lon,
                CodCollectedAmount: codAmt,
                CodCollectionMethod: codAmt.HasValue ? CodMethod : null,
                Notes: "Completed via ShipFlow Mobile");

            var outcome = await _syncEngine.ExecuteOrEnqueueAsync(
                "DELIVERY_COMPLETE",
                Delivery.AwbNumber,
                new DeliveryCompleteSyncPayload(Delivery.ShipmentId, pod));

            StatusMessage = outcome.Message;
            PendingSyncCount = await _syncEngine.GetPendingCountAsync();
            await _navigation.GoToAsync("//dashboard");
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed partial class FailedDeliveryViewModel : BaseViewModel
{
    private readonly OfflineSyncEngine _syncEngine;
    private readonly IDeviceCapabilityService _deviceService;
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private DeliveryAssignmentDto? _delivery;

    [ObservableProperty]
    private string _failureReasonCode = "CUSTOMER_UNAVAILABLE";

    [ObservableProperty]
    private string _remarks = string.Empty;

    [ObservableProperty]
    private string _evidencePhotoPath = string.Empty;

    public IReadOnlyList<string> FailureReasons { get; } =
    [
        "CUSTOMER_UNAVAILABLE",
        "WRONG_ADDRESS",
        "REFUSED_BY_RECEIVER",
        "PREMISES_CLOSED",
        "COD_NOT_READY"
    ];

    public FailedDeliveryViewModel(
        OfflineSyncEngine syncEngine,
        IDeviceCapabilityService deviceService,
        INavigationService navigation)
    {
        _syncEngine = syncEngine;
        _deviceService = deviceService;
        _navigation = navigation;
        Title = "Failed Delivery";
    }

    public void Initialize(DeliveryAssignmentDto item) => Delivery = item;

    [RelayCommand]
    public async Task CaptureEvidencePhotoAsync()
    {
        var path = await _deviceService.CapturePhotoFilePathAsync();
        if (!string.IsNullOrWhiteSpace(path))
        {
            EvidencePhotoPath = path;
        }
    }

    [RelayCommand]
    public async Task SubmitFailureAsync()
    {
        if (Delivery is null) return;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var outcome = await _syncEngine.ExecuteOrEnqueueAsync(
                "DELIVERY_FAIL",
                Delivery.AwbNumber,
                new DeliveryFailSyncPayload(
                    Delivery.ShipmentId,
                    FailureReasonCode,
                    string.IsNullOrWhiteSpace(Remarks) ? null : Remarks.Trim(),
                    string.IsNullOrWhiteSpace(EvidencePhotoPath) ? null : EvidencePhotoPath));

            StatusMessage = outcome.Message;
            PendingSyncCount = await _syncEngine.GetPendingCountAsync();
            await _navigation.GoToAsync("//dashboard");
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed partial class OfflineQueueViewModel : BaseViewModel
{
    private readonly MobileDatabase _database;
    private readonly OfflineSyncEngine _syncEngine;

    public ObservableCollection<OfflineSyncRecord> QueueItems { get; } = [];

    public OfflineQueueViewModel(MobileDatabase database, OfflineSyncEngine syncEngine)
    {
        _database = database;
        _syncEngine = syncEngine;
        Title = "Offline Queue";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            QueueItems.Clear();
            foreach (var item in await _database.GetAllQueueItemsAsync()) QueueItems.Add(item);
            PendingSyncCount = await _database.GetPendingCountAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task SyncNowAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var outcome = await _syncEngine.SyncPendingQueueAsync();
            StatusMessage = outcome.Summary;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task RetryItemAsync(OfflineSyncRecord item)
    {
        await _syncEngine.RetryItemAsync(item.ClientOperationId);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task DismissItemAsync(OfflineSyncRecord item)
    {
        await _syncEngine.DismissItemAsync(item.ClientOperationId);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task ClearCompletedAsync()
    {
        await _database.ClearCompletedQueueAsync();
        await LoadAsync();
    }
}

public sealed partial class SyncHistoryViewModel : BaseViewModel
{
    private readonly MobileDatabase _database;

    public ObservableCollection<SyncHistoryRecord> HistoryItems { get; } = [];

    public SyncHistoryViewModel(MobileDatabase database)
    {
        _database = database;
        Title = "Sync History";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            HistoryItems.Clear();
            foreach (var h in await _database.GetSyncHistoryAsync()) HistoryItems.Add(h);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
