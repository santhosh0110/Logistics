using CommunityToolkit.Mvvm.ComponentModel;

namespace ShipFlow.Mobile.Core.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private int _pendingSyncCount;

    [ObservableProperty]
    private bool _isOnline = true;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private string? _errorMessage;
}
