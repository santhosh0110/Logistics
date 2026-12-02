using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShipFlow.Mobile.Core.Models;
using ShipFlow.Mobile.Core.Services;

namespace ShipFlow.Mobile.Core.ViewModels;

public sealed partial class SplashViewModel : BaseViewModel
{
    private readonly ISecureTokenStore _tokenStore;
    private readonly OfflineSyncEngine _syncEngine;
    private readonly INavigationService _navigation;

    public SplashViewModel(ISecureTokenStore tokenStore, OfflineSyncEngine syncEngine, INavigationService navigation)
    {
        _tokenStore = tokenStore;
        _syncEngine = syncEngine;
        _navigation = navigation;
        Title = "ShipFlow";
    }

    [RelayCommand]
    public async Task InitializeAsync()
    {
        IsBusy = true;
        try
        {
            var token = await _tokenStore.GetAccessTokenAsync();
            if (string.IsNullOrWhiteSpace(token))
            {
                await _navigation.GoToAsync("//login");
                return;
            }

            try
            {
                await _syncEngine.RefreshBootstrapAsync();
            }
            catch
            {
                // Offline startup uses cached SQLite tasks.
            }

            await _navigation.GoToAsync("//dashboard");
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed partial class LoginViewModel : BaseViewModel
{
    private readonly IMobileApiClient _apiClient;
    private readonly ISecureTokenStore _tokenStore;
    private readonly OfflineSyncEngine _syncEngine;
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _apiBaseUrl = string.Empty;

    public LoginViewModel(
        IMobileApiClient apiClient,
        ISecureTokenStore tokenStore,
        OfflineSyncEngine syncEngine,
        INavigationService navigation)
    {
        _apiClient = apiClient;
        _tokenStore = tokenStore;
        _syncEngine = syncEngine;
        _navigation = navigation;
        Title = "Field Login";
    }

    [RelayCommand]
    public async Task LoadDefaultsAsync()
    {
        ApiBaseUrl = await _tokenStore.GetBaseUrlAsync();
    }

    [RelayCommand]
    public async Task SignInAsync()
    {
        ErrorMessage = null;
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Email and password are required.";
            return;
        }

        IsBusy = true;
        try
        {
            if (!string.IsNullOrWhiteSpace(ApiBaseUrl))
            {
                await _tokenStore.SetBaseUrlAsync(ApiBaseUrl.Trim());
            }

            await _apiClient.LoginAsync(Email, Password);
            await _syncEngine.RefreshBootstrapAsync();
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

public sealed partial class DashboardViewModel : BaseViewModel
{
    private readonly OfflineSyncEngine _syncEngine;
    private readonly ISecureTokenStore _tokenStore;
    private readonly IConnectivityService _connectivity;
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private string _userName = "Courier";

    [ObservableProperty]
    private string _branchSummary = "All Branches";

    [ObservableProperty]
    private int _pickupCount;

    [ObservableProperty]
    private int _deliveryCount;

    [ObservableProperty]
    private int _tripCount;

    public DashboardViewModel(
        OfflineSyncEngine syncEngine,
        ISecureTokenStore tokenStore,
        IConnectivityService connectivity,
        INavigationService navigation)
    {
        _syncEngine = syncEngine;
        _tokenStore = tokenStore;
        _connectivity = connectivity;
        _navigation = navigation;
        Title = "Field Dashboard";
        IsOnline = _connectivity.IsOnline;
        _connectivity.ConnectivityChanged += (_, online) => IsOnline = online;
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            IsOnline = _connectivity.IsOnline;
            if (IsOnline)
            {
                await _syncEngine.SyncPendingQueueAsync();
                await _syncEngine.RefreshBootstrapAsync();
            }

            var user = await _tokenStore.GetCachedUserAsync();
            if (user is not null)
            {
                UserName = user.FullName;
                var activeId = await _tokenStore.GetActiveBranchIdAsync();
                var branch = user.Branches.FirstOrDefault(b => b.Id == activeId) ?? user.Branches.FirstOrDefault();
                BranchSummary = branch is not null ? $"{branch.BranchCode} — {branch.Name}" : "Tenant HQ";
            }

            PickupCount = (await _syncEngine.GetCachedPickupsAsync()).Count;
            DeliveryCount = (await _syncEngine.GetCachedDeliveriesAsync()).Count;
            TripCount = (await _syncEngine.GetCachedTripsAsync()).Count;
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
    public Task NavigateAsync(string route) => _navigation.GoToAsync(route);
}

public sealed partial class ProfileSettingsViewModel : BaseViewModel
{
    private readonly ISecureTokenStore _tokenStore;
    private readonly IMobileApiClient _apiClient;
    private readonly OfflineSyncEngine _syncEngine;
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private string _fullName = string.Empty;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _rolesSummary = string.Empty;

    [ObservableProperty]
    private string _permissionsSummary = string.Empty;

    [ObservableProperty]
    private string _apiBaseUrl = string.Empty;

    [ObservableProperty]
    private BranchSummaryDto? _selectedBranch;

    public ObservableCollection<BranchSummaryDto> Branches { get; } = [];

    public ProfileSettingsViewModel(
        ISecureTokenStore tokenStore,
        IMobileApiClient apiClient,
        OfflineSyncEngine syncEngine,
        INavigationService navigation)
    {
        _tokenStore = tokenStore;
        _apiClient = apiClient;
        _syncEngine = syncEngine;
        _navigation = navigation;
        Title = "Profile & Settings";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        var user = await _tokenStore.GetCachedUserAsync();
        ApiBaseUrl = await _tokenStore.GetBaseUrlAsync();
        PendingSyncCount = await _syncEngine.GetPendingCountAsync();

        if (user is null) return;
        FullName = user.FullName;
        Email = user.Email;
        RolesSummary = string.Join(", ", user.Roles);
        PermissionsSummary = string.Join(", ", user.Permissions);

        Branches.Clear();
        foreach (var b in user.Branches) Branches.Add(b);

        var activeId = await _tokenStore.GetActiveBranchIdAsync();
        SelectedBranch = Branches.FirstOrDefault(b => b.Id == activeId) ?? Branches.FirstOrDefault();
    }

    [RelayCommand]
    public async Task SaveSettingsAsync()
    {
        if (SelectedBranch is not null)
        {
            await _tokenStore.SetActiveBranchIdAsync(SelectedBranch.Id);
        }

        if (!string.IsNullOrWhiteSpace(ApiBaseUrl))
        {
            await _tokenStore.SetBaseUrlAsync(ApiBaseUrl.Trim());
        }

        StatusMessage = "Settings saved locally.";
    }

    [RelayCommand]
    public async Task LogoutAsync()
    {
        await _apiClient.LogoutAsync();
        await _navigation.GoToAsync("//login");
    }
}
