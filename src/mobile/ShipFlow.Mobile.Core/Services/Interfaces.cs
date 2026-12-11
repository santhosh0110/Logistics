using ShipFlow.Mobile.Core.Models;

namespace ShipFlow.Mobile.Core.Services;

public sealed class MobileApiException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }

    public MobileApiException(int statusCode, string errorCode, string message) : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }
}

public interface ISecureTokenStore
{
    Task<string?> GetAccessTokenAsync();
    Task<string?> GetRefreshTokenAsync();
    Task SaveSessionAsync(AuthTokenResponse session);
    Task<UserProfileDto?> GetCachedUserAsync();
    Task<CompanySettingDto?> GetCachedSettingsAsync();
    Task SaveBootstrapMetadataAsync(UserProfileDto user, CompanySettingDto settings);
    Task<Guid?> GetActiveBranchIdAsync();
    Task SetActiveBranchIdAsync(Guid branchId);
    Task<string> GetBaseUrlAsync();
    Task SetBaseUrlAsync(string baseUrl);
    Task ClearSessionAsync();
}

public interface IConnectivityService
{
    bool IsOnline { get; }
    event EventHandler<bool>? ConnectivityChanged;
}

public interface IDeviceCapabilityService
{
    Task<bool> EnsureCameraPermissionAsync();
    Task<string?> CapturePhotoFilePathAsync();
    Task<(decimal? Latitude, decimal? Longitude)> TryGetCurrentGpsAsync();
    Task OpenMapsAsync(string addressOrQuery);
    Task OpenDialerAsync(string phoneNumber);
}

public interface INavigationService
{
    Task GoToAsync(string route, IDictionary<string, object>? parameters = null);
    Task GoBackAsync();
}

public interface IMobileApiClient
{
    Task<AuthTokenResponse> LoginAsync(string email, string password, CancellationToken cancellationToken = default);
    Task LogoutAsync(CancellationToken cancellationToken = default);
    Task<MobileBootstrapDto> GetBootstrapAsync(CancellationToken cancellationToken = default);
    Task<MobileSyncBatchResponse> SyncBatchAsync(MobileSyncBatchRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BagDto>> GetBagsAsync(CancellationToken cancellationToken = default);
    Task<BagDto> CreateBagAsync(CreateBagRequest request, CancellationToken cancellationToken = default);
    Task RemoveShipmentFromBagAsync(Guid bagId, Guid shipmentId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManifestDto>> GetManifestsAsync(CancellationToken cancellationToken = default);
    Task<ManifestDto> AddManifestItemAsync(Guid manifestId, AddManifestItemRequest request, CancellationToken cancellationToken = default);
    Task<ManifestDto> CloseManifestAsync(Guid manifestId, CancellationToken cancellationToken = default);
    Task<ManifestDto> DispatchManifestAsync(Guid manifestId, CancellationToken cancellationToken = default);
    Task<WarehouseScanResultDto> ReceiveDestinationAsync(ReceiveDestinationRequest request, CancellationToken cancellationToken = default);
    Task RecordTransitEventAsync(Guid manifestId, RecordTransitEventRequest request, CancellationToken cancellationToken = default);
    Task<PodMediaUploadResultDto> UploadPodMediaAsync(Guid shipmentId, Stream fileStream, string fileName, CancellationToken cancellationToken = default);
    Task<UserProfileDto> UpdatePreferencesAsync(UpdateUserPreferencesRequest request, CancellationToken cancellationToken = default);
}
