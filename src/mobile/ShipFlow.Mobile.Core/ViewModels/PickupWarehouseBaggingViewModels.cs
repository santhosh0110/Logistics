using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShipFlow.Mobile.Core.Models;
using ShipFlow.Mobile.Core.Services;

namespace ShipFlow.Mobile.Core.ViewModels;

public sealed partial class PickupsViewModel : BaseViewModel
{
    private readonly OfflineSyncEngine _syncEngine;
    private readonly INavigationService _navigation;

    public ObservableCollection<PickupDto> Pickups { get; } = [];

    public PickupsViewModel(OfflineSyncEngine syncEngine, INavigationService navigation)
    {
        _syncEngine = syncEngine;
        _navigation = navigation;
        Title = "Assigned Pickups";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            await _syncEngine.RefreshBootstrapAsync();
        }
        catch
        {
            // Keep cached pickups if offline.
        }

        try
        {
            Pickups.Clear();
            foreach (var p in await _syncEngine.GetCachedPickupsAsync())
            {
                Pickups.Add(p);
            }

            PendingSyncCount = await _syncEngine.GetPendingCountAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public Task OpenPickupAsync(PickupDto pickup)
        => _navigation.GoToAsync("pickup-details", new Dictionary<string, object> { ["Pickup"] = pickup });
}

public sealed partial class PickupDetailsViewModel : BaseViewModel
{
    private readonly OfflineSyncEngine _syncEngine;
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private PickupDto? _pickup;

    [ObservableProperty]
    private string _awbInput = string.Empty;

    [ObservableProperty]
    private string _remarks = string.Empty;

    [ObservableProperty]
    private string _failureReasonCode = "CUSTOMER_UNAVAILABLE";

    public IReadOnlyList<string> FailureReasons { get; } =
    [
        "CUSTOMER_UNAVAILABLE",
        "PARCEL_NOT_READY",
        "ADDRESS_INCORRECT",
        "CANCELLED_BY_SENDER"
    ];

    public PickupDetailsViewModel(OfflineSyncEngine syncEngine, INavigationService navigation)
    {
        _syncEngine = syncEngine;
        _navigation = navigation;
        Title = "Pickup Details";
    }

    public void Initialize(PickupDto pickup)
    {
        Pickup = pickup;
        AwbInput = pickup.AwbNumber;
        ErrorMessage = null;
        StatusMessage = null;
    }

    [RelayCommand]
    public async Task ConfirmPickupAsync()
    {
        if (Pickup is null) return;
        ErrorMessage = null;
        IsBusy = true;
        try
        {
            var awb = string.IsNullOrWhiteSpace(AwbInput) ? Pickup.AwbNumber : AwbInput.Trim();
            var outcome = await _syncEngine.ExecuteOrEnqueueAsync(
                "PICKUP_CONFIRM",
                awb,
                new PickupConfirmSyncPayload(Pickup.Id, string.IsNullOrWhiteSpace(Remarks) ? null : Remarks.Trim()));
            StatusMessage = outcome.Message;
            PendingSyncCount = await _syncEngine.GetPendingCountAsync();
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
    public async Task FailPickupAsync()
    {
        if (Pickup is null) return;
        ErrorMessage = null;
        IsBusy = true;
        try
        {
            var outcome = await _syncEngine.ExecuteOrEnqueueAsync(
                "PICKUP_FAIL",
                Pickup.AwbNumber,
                new PickupFailSyncPayload(Pickup.Id, FailureReasonCode, string.IsNullOrWhiteSpace(Remarks) ? null : Remarks.Trim()));
            StatusMessage = outcome.Message;
            PendingSyncCount = await _syncEngine.GetPendingCountAsync();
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
    public Task OpenScannerAsync() => _navigation.GoToAsync("scanner");
}

public sealed partial class BarcodeScannerViewModel : BaseViewModel
{
    private readonly IDeviceCapabilityService _deviceService;
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private string _scannedCode = string.Empty;

    [ObservableProperty]
    private bool _hasCameraPermission;

    public string TargetRoute { get; set; } = string.Empty;

    public BarcodeScannerViewModel(IDeviceCapabilityService deviceService, INavigationService navigation)
    {
        _deviceService = deviceService;
        _navigation = navigation;
        Title = "Barcode Scanner";
    }

    [RelayCommand]
    public async Task CheckPermissionAsync()
    {
        HasCameraPermission = await _deviceService.EnsureCameraPermissionAsync();
        if (!HasCameraPermission)
        {
            StatusMessage = "Camera permission unavailable; enter AWB or use hardware scanner wedge below.";
        }
    }

    [RelayCommand]
    public async Task SubmitScanAsync()
    {
        if (string.IsNullOrWhiteSpace(ScannedCode))
        {
            ErrorMessage = "Enter or scan a valid AWB / Bag / Manifest code.";
            return;
        }

        var code = ScannedCode.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(TargetRoute))
        {
            await _navigation.GoToAsync(TargetRoute, new Dictionary<string, object> { ["ScannedAwb"] = code });
            return;
        }

        await _navigation.GoBackAsync();
    }
}

public sealed partial class WarehouseOperationsViewModel : BaseViewModel
{
    private readonly OfflineSyncEngine _syncEngine;
    private readonly IMobileApiClient _apiClient;
    private readonly ISecureTokenStore _tokenStore;

    [ObservableProperty]
    private string _awbNumber = string.Empty;

    [ObservableProperty]
    private string _condition = "GOOD";

    [ObservableProperty]
    private string _sortingCategory = "EXPRESS";

    [ObservableProperty]
    private string _notes = string.Empty;

    [ObservableProperty]
    private bool _markAsDamaged;

    [ObservableProperty]
    private bool _isDestinationMode;

    [ObservableProperty]
    private string _customsAction = "CLEARANCE";

    public IReadOnlyList<string> Conditions { get; } = ["GOOD", "DAMAGED", "PARTIAL", "MISROUTED"];
    public IReadOnlyList<string> SortCategories { get; } = ["LOCAL", "INTRA_STATE", "INTER_STATE", "EXPRESS", "HOLD"];
    public IReadOnlyList<string> CustomsActions { get; } = ["CLEARANCE", "HOLD", "RELEASE"];

    public WarehouseOperationsViewModel(
        OfflineSyncEngine syncEngine,
        IMobileApiClient apiClient,
        ISecureTokenStore tokenStore)
    {
        _syncEngine = syncEngine;
        _apiClient = apiClient;
        _tokenStore = tokenStore;
        Title = "Warehouse Scanning";
    }

    private async Task<Guid> ResolveBranchIdAsync()
    {
        var branchId = await _tokenStore.GetActiveBranchIdAsync();
        if (branchId is not null && branchId.Value != Guid.Empty) return branchId.Value;

        var user = await _tokenStore.GetCachedUserAsync();
        return user?.Branches.FirstOrDefault()?.Id ?? Guid.Empty;
    }

    [RelayCommand]
    public async Task ReceiveAsync()
    {
        ErrorMessage = null;
        if (string.IsNullOrWhiteSpace(AwbNumber))
        {
            ErrorMessage = "AWB number is required.";
            return;
        }

        IsBusy = true;
        try
        {
            var branchId = await ResolveBranchIdAsync();
            if (IsDestinationMode)
            {
                var res = await _apiClient.ReceiveDestinationAsync(new ReceiveDestinationRequest(
                    AwbNumber.Trim(), branchId, Condition, string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim()));
                StatusMessage = $"{res.AwbNumber}: {res.CurrentStatus} ({res.Message})";
            }
            else
            {
                var outcome = await _syncEngine.ExecuteOrEnqueueAsync(
                    "ORIGIN_RECEIVE",
                    AwbNumber.Trim(),
                    new OriginReceiveSyncPayload(branchId, Condition, string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim(), MarkAsDamaged));
                StatusMessage = outcome.Message;
            }

            AwbNumber = string.Empty;
            Notes = string.Empty;
            PendingSyncCount = await _syncEngine.GetPendingCountAsync();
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
    public async Task SortAsync()
    {
        ErrorMessage = null;
        if (string.IsNullOrWhiteSpace(AwbNumber))
        {
            ErrorMessage = "AWB number is required.";
            return;
        }

        IsBusy = true;
        try
        {
            var branchId = await ResolveBranchIdAsync();
            var outcome = await _syncEngine.ExecuteOrEnqueueAsync(
                "SORT",
                AwbNumber.Trim(),
                new SortSyncPayload(branchId, SortingCategory, string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim()));
            StatusMessage = outcome.Message;
            AwbNumber = string.Empty;
            Notes = string.Empty;
            PendingSyncCount = await _syncEngine.GetPendingCountAsync();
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
    public async Task RecordCustomsScanAsync()
    {
        ErrorMessage = null;
        if (string.IsNullOrWhiteSpace(AwbNumber))
        {
            ErrorMessage = "AWB number is required.";
            return;
        }

        IsBusy = true;
        try
        {
            var branchId = await ResolveBranchIdAsync();
            var reason = string.IsNullOrWhiteSpace(Notes) ? $"Mobile customs scan ({CustomsAction})" : Notes.Trim();
            var outcome = await _syncEngine.ExecuteOrEnqueueAsync(
                "CUSTOMS_SCAN",
                AwbNumber.Trim(),
                new CustomsScanSyncPayload(branchId == Guid.Empty ? null : branchId, CustomsAction, reason));
            StatusMessage = outcome.Message;
            AwbNumber = string.Empty;
            Notes = string.Empty;
            PendingSyncCount = await _syncEngine.GetPendingCountAsync();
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

public sealed partial class BaggingViewModel : BaseViewModel
{
    private readonly OfflineSyncEngine _syncEngine;
    private readonly IMobileApiClient _apiClient;
    private readonly ISecureTokenStore _tokenStore;

    public ObservableCollection<BagDto> Bags { get; } = [];
    public ObservableCollection<BranchSummaryDto> Branches { get; } = [];

    [ObservableProperty]
    private BagDto? _selectedBag;

    [ObservableProperty]
    private BranchSummaryDto? _destinationBranch;

    [ObservableProperty]
    private string _awbToBag = string.Empty;

    [ObservableProperty]
    private string _newBagCode = string.Empty;

    public BaggingViewModel(
        OfflineSyncEngine syncEngine,
        IMobileApiClient apiClient,
        ISecureTokenStore tokenStore)
    {
        _syncEngine = syncEngine;
        _apiClient = apiClient;
        _tokenStore = tokenStore;
        Title = "Bagging & Sealing";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var user = await _tokenStore.GetCachedUserAsync();
            Branches.Clear();
            if (user is not null)
            {
                foreach (var b in user.Branches) Branches.Add(b);
                DestinationBranch ??= Branches.LastOrDefault();
            }

            Bags.Clear();
            foreach (var bag in await _apiClient.GetBagsAsync()) Bags.Add(bag);
            SelectedBag ??= Bags.FirstOrDefault();
            PendingSyncCount = await _syncEngine.GetPendingCountAsync();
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
    public async Task CreateBagAsync()
    {
        ErrorMessage = null;
        var originId = await _tokenStore.GetActiveBranchIdAsync() ?? Branches.FirstOrDefault()?.Id ?? Guid.Empty;
        var destId = DestinationBranch?.Id ?? originId;
        if (originId == Guid.Empty) return;

        IsBusy = true;
        try
        {
            var created = await _apiClient.CreateBagAsync(new CreateBagRequest(originId, destId, string.IsNullOrWhiteSpace(NewBagCode) ? null : NewBagCode.Trim()));
            Bags.Insert(0, created);
            SelectedBag = created;
            NewBagCode = string.Empty;
            StatusMessage = $"Created bag {created.BagCode}.";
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
    public async Task AddAwbToBagAsync()
    {
        if (SelectedBag is null || string.IsNullOrWhiteSpace(AwbToBag))
        {
            ErrorMessage = "Select a bag and scan an AWB.";
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var outcome = await _syncEngine.ExecuteOrEnqueueAsync("BAG_ADD", AwbToBag.Trim(), new BagAddSyncPayload(SelectedBag.Id));
            StatusMessage = outcome.Message;
            AwbToBag = string.Empty;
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
    public async Task SealSelectedBagAsync()
    {
        if (SelectedBag is null) return;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var outcome = await _syncEngine.ExecuteOrEnqueueAsync("BAG_SEAL", SelectedBag.BagCode, new BagSealSyncPayload(SelectedBag.Id));
            StatusMessage = outcome.Message;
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
    public async Task UnbagShipmentAsync(BagShipmentItemDto shipment)
    {
        if (SelectedBag is null) return;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            await _apiClient.RemoveShipmentFromBagAsync(SelectedBag.Id, shipment.ShipmentId);
            StatusMessage = $"Removed {shipment.AwbNumber} from bag.";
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
}
