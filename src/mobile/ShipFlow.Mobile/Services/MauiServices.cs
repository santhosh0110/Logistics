using System.Text;
using System.Text.Json;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.Communication;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Media;
using Microsoft.Maui.Networking;
using Microsoft.Maui.Storage;
using ShipFlow.Mobile.Core.Models;
using ShipFlow.Mobile.Core.Services;

namespace ShipFlow.Mobile.Services;

public sealed class MauiSecureTokenStore : ISecureTokenStore
{
    private const string AccessTokenKey = "sf_access_token";
    private const string RefreshTokenKey = "sf_refresh_token";
    private const string UserJsonKey = "sf_user_json";
    private const string SettingsJsonKey = "sf_settings_json";
    private const string ActiveBranchKey = "sf_active_branch";
    private const string BaseUrlKey = "sf_api_base_url";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<string?> GetAccessTokenAsync() => await SecureStorage.Default.GetAsync(AccessTokenKey);
    public async Task<string?> GetRefreshTokenAsync() => await SecureStorage.Default.GetAsync(RefreshTokenKey);

    public async Task SaveSessionAsync(AuthTokenResponse session)
    {
        await SecureStorage.Default.SetAsync(AccessTokenKey, session.AccessToken);
        await SecureStorage.Default.SetAsync(RefreshTokenKey, session.RefreshToken);
        Preferences.Default.Set(UserJsonKey, JsonSerializer.Serialize(session.User, JsonOptions));
        if (session.User.Branches.Count > 0 && !Preferences.Default.ContainsKey(ActiveBranchKey))
        {
            Preferences.Default.Set(ActiveBranchKey, session.User.Branches[0].Id.ToString());
        }
    }

    public Task<UserProfileDto?> GetCachedUserAsync()
    {
        var json = Preferences.Default.Get(UserJsonKey, string.Empty);
        return Task.FromResult(string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<UserProfileDto>(json, JsonOptions));
    }

    public Task<CompanySettingDto?> GetCachedSettingsAsync()
    {
        var json = Preferences.Default.Get(SettingsJsonKey, string.Empty);
        return Task.FromResult(string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<CompanySettingDto>(json, JsonOptions));
    }

    public Task SaveBootstrapMetadataAsync(UserProfileDto user, CompanySettingDto settings)
    {
        Preferences.Default.Set(UserJsonKey, JsonSerializer.Serialize(user, JsonOptions));
        Preferences.Default.Set(SettingsJsonKey, JsonSerializer.Serialize(settings, JsonOptions));
        return Task.CompletedTask;
    }

    public Task<Guid?> GetActiveBranchIdAsync()
    {
        var raw = Preferences.Default.Get(ActiveBranchKey, string.Empty);
        return Task.FromResult(Guid.TryParse(raw, out var id) ? id : (Guid?)null);
    }

    public Task SetActiveBranchIdAsync(Guid branchId)
    {
        Preferences.Default.Set(ActiveBranchKey, branchId.ToString());
        return Task.CompletedTask;
    }

    public Task<string> GetBaseUrlAsync()
    {
        var fallback = DeviceInfo.Platform == DevicePlatform.Android
            ? "http://10.0.2.2:5000"
            : "http://localhost:5000";
        return Task.FromResult(Preferences.Default.Get(BaseUrlKey, fallback));
    }

    public Task SetBaseUrlAsync(string baseUrl)
    {
        Preferences.Default.Set(BaseUrlKey, baseUrl);
        return Task.CompletedTask;
    }

    public Task ClearSessionAsync()
    {
        SecureStorage.Default.Remove(AccessTokenKey);
        SecureStorage.Default.Remove(RefreshTokenKey);
        Preferences.Default.Remove(UserJsonKey);
        Preferences.Default.Remove(SettingsJsonKey);
        Preferences.Default.Remove(ActiveBranchKey);
        return Task.CompletedTask;
    }
}

public sealed class MauiConnectivityService : IConnectivityService
{
    public MauiConnectivityService()
    {
        Connectivity.Current.ConnectivityChanged += (_, e) =>
        {
            ConnectivityChanged?.Invoke(this, e.NetworkAccess == NetworkAccess.Internet);
        };
    }

    public bool IsOnline => Connectivity.Current.NetworkAccess == NetworkAccess.Internet;
    public event EventHandler<bool>? ConnectivityChanged;
}

public sealed class MauiDeviceCapabilityService : IDeviceCapabilityService
{
    public async Task<bool> EnsureCameraPermissionAsync()
    {
        var status = await Permissions.CheckStatusAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted)
        {
            status = await Permissions.RequestAsync<Permissions.Camera>();
        }

        return status == PermissionStatus.Granted;
    }

    public async Task<string?> CapturePhotoFilePathAsync()
    {
        if (!MediaPicker.Default.IsCaptureSupported)
        {
            return null;
        }

        if (!await EnsureCameraPermissionAsync())
        {
            return null;
        }

        var photo = await MediaPicker.Default.CapturePhotoAsync();
        if (photo is null)
        {
            return null;
        }

        var targetPath = Path.Combine(FileSystem.CacheDirectory, $"pod-{Guid.NewGuid():N}.jpg");
        await using var source = await photo.OpenReadAsync();
        await using var dest = File.Create(targetPath);
        await source.CopyToAsync(dest);
        return targetPath;
    }

    public async Task<(decimal? Latitude, decimal? Longitude)> TryGetCurrentGpsAsync()
    {
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted)
            {
                status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            }

            if (status != PermissionStatus.Granted)
            {
                return (null, null);
            }

            var location = await Geolocation.Default.GetLastKnownLocationAsync()
                           ?? await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(5)));

            return location is null
                ? (null, null)
                : ((decimal)Math.Round(location.Latitude, 6), (decimal)Math.Round(location.Longitude, 6));
        }
        catch
        {
            return (null, null);
        }
    }

    public async Task OpenMapsAsync(string addressOrQuery)
    {
        if (string.IsNullOrWhiteSpace(addressOrQuery)) return;
        await Launcher.Default.OpenAsync($"https://maps.google.com/?q={Uri.EscapeDataString(addressOrQuery)}");
    }

    public Task OpenDialerAsync(string phoneNumber)
    {
        if (PhoneDialer.Default.IsSupported && !string.IsNullOrWhiteSpace(phoneNumber))
        {
            PhoneDialer.Default.Open(phoneNumber);
        }

        return Task.CompletedTask;
    }
}

public sealed class MauiNavigationService : INavigationService
{
    public Task GoToAsync(string route, IDictionary<string, object>? parameters = null)
    {
        if (Shell.Current is null) return Task.CompletedTask;
        return parameters is null
            ? Shell.Current.GoToAsync(route)
            : Shell.Current.GoToAsync(route, parameters);
    }

    public Task GoBackAsync() => Shell.Current is null ? Task.CompletedTask : Shell.Current.GoToAsync("..");
}

public sealed class SignatureCanvasDrawable : IDrawable
{
    private readonly List<List<PointF>> _strokes = [];
    private List<PointF>? _activeStroke;

    public bool HasStrokes => _strokes.Any(s => s.Count > 1);

    public void StartStroke(PointF point)
    {
        _activeStroke = [point];
        _strokes.Add(_activeStroke);
    }

    public void AddPoint(PointF point)
    {
        _activeStroke?.Add(point);
    }

    public void Clear()
    {
        _strokes.Clear();
        _activeStroke = null;
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(dirtyRect);
        canvas.StrokeColor = Color.FromArgb("#1E3A8A");
        canvas.StrokeSize = 3f;
        canvas.StrokeLineCap = LineCap.Round;

        foreach (var stroke in _strokes)
        {
            for (var i = 1; i < stroke.Count; i++)
            {
                canvas.DrawLine(stroke[i - 1], stroke[i]);
            }
        }
    }

    public string SaveSvgFile(string awbNumber)
    {
        var sb = new StringBuilder();
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"360\" height=\"200\">");
        foreach (var stroke in _strokes)
        {
            if (stroke.Count < 2) continue;
            var pts = string.Join(" ", stroke.Select(p => $"{p.X:F1},{p.Y:F1}"));
            sb.Append($"<polyline fill=\"none\" stroke=\"#1E3A8A\" stroke-width=\"3\" points=\"{pts}\" />");
        }

        sb.Append("</svg>");
        var path = Path.Combine(FileSystem.CacheDirectory, $"sig-{awbNumber}-{DateTime.UtcNow:yyyyMMddHHmmss}.svg");
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
