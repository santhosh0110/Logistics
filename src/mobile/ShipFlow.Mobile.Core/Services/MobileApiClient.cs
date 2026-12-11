using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ShipFlow.Mobile.Core.Models;

namespace ShipFlow.Mobile.Core.Services;

public sealed class MobileApiClient : IMobileApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly ISecureTokenStore _tokenStore;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    public MobileApiClient(HttpClient httpClient, ISecureTokenStore tokenStore)
    {
        _httpClient = httpClient;
        _tokenStore = tokenStore;
    }

    public async Task<AuthTokenResponse> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var session = await SendAsync<AuthTokenResponse>(
            HttpMethod.Post,
            "/api/v1/auth/login",
            new LoginRequest(email.Trim(), password, "Mobile"),
            requiresAuth: false,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        await _tokenStore.SaveSessionAsync(session).ConfigureAwait(false);
        return session;
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var refreshToken = await _tokenStore.GetRefreshTokenAsync().ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(refreshToken))
            {
                await SendAsync<object>(
                    HttpMethod.Post,
                    "/api/v1/auth/logout",
                    new RefreshRequest(refreshToken),
                    requiresAuth: true,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            // Local tokens must still be cleared even if offline during logout.
        }
        finally
        {
            await _tokenStore.ClearSessionAsync().ConfigureAwait(false);
        }
    }

    public Task<MobileBootstrapDto> GetBootstrapAsync(CancellationToken cancellationToken = default)
        => SendAsync<MobileBootstrapDto>(HttpMethod.Get, "/api/v1/mobile/bootstrap", null, true, cancellationToken);

    public Task<MobileSyncBatchResponse> SyncBatchAsync(MobileSyncBatchRequest request, CancellationToken cancellationToken = default)
        => SendAsync<MobileSyncBatchResponse>(HttpMethod.Post, "/api/v1/mobile/sync", request, true, cancellationToken);

    public async Task<IReadOnlyList<BagDto>> GetBagsAsync(CancellationToken cancellationToken = default)
    {
        var page = await SendAsync<PagedResult<BagDto>>(HttpMethod.Get, "/api/v1/bags?page=1&pageSize=50", null, true, cancellationToken).ConfigureAwait(false);
        return page.Items;
    }

    public Task<BagDto> CreateBagAsync(CreateBagRequest request, CancellationToken cancellationToken = default)
        => SendAsync<BagDto>(HttpMethod.Post, "/api/v1/bags", request, true, cancellationToken);

    public Task RemoveShipmentFromBagAsync(Guid bagId, Guid shipmentId, CancellationToken cancellationToken = default)
        => SendNoContentAsync(HttpMethod.Delete, $"/api/v1/bags/{bagId}/shipments/{shipmentId}", cancellationToken);

    public async Task<IReadOnlyList<ManifestDto>> GetManifestsAsync(CancellationToken cancellationToken = default)
    {
        var page = await SendAsync<PagedResult<ManifestDto>>(HttpMethod.Get, "/api/v1/manifests?page=1&pageSize=50", null, true, cancellationToken).ConfigureAwait(false);
        return page.Items;
    }

    public Task<ManifestDto> AddManifestItemAsync(Guid manifestId, AddManifestItemRequest request, CancellationToken cancellationToken = default)
        => SendAsync<ManifestDto>(HttpMethod.Post, $"/api/v1/manifests/{manifestId}/items", request, true, cancellationToken);

    public Task<ManifestDto> CloseManifestAsync(Guid manifestId, CancellationToken cancellationToken = default)
        => SendAsync<ManifestDto>(HttpMethod.Post, $"/api/v1/manifests/{manifestId}/close", new { }, true, cancellationToken);

    public Task<ManifestDto> DispatchManifestAsync(Guid manifestId, CancellationToken cancellationToken = default)
        => SendAsync<ManifestDto>(HttpMethod.Post, $"/api/v1/manifests/{manifestId}/dispatch", null, true, cancellationToken);

    public Task<WarehouseScanResultDto> ReceiveDestinationAsync(ReceiveDestinationRequest request, CancellationToken cancellationToken = default)
        => SendAsync<WarehouseScanResultDto>(HttpMethod.Post, "/api/v1/warehouse/receive-destination", request, true, cancellationToken);

    public Task RecordTransitEventAsync(Guid manifestId, RecordTransitEventRequest request, CancellationToken cancellationToken = default)
        => SendAsync<object>(HttpMethod.Post, $"/api/v1/transit/manifests/{manifestId}/events", request, true, cancellationToken);

    public Task<UserProfileDto> UpdatePreferencesAsync(UpdateUserPreferencesRequest request, CancellationToken cancellationToken = default)
        => SendAsync<UserProfileDto>(HttpMethod.Put, "/api/v1/auth/me/preferences", request, true, cancellationToken);

    public async Task<PodMediaUploadResultDto> UploadPodMediaAsync(Guid shipmentId, Stream fileStream, string fileName, CancellationToken cancellationToken = default)
    {
        var baseUrl = await _tokenStore.GetBaseUrlAsync().ConfigureAwait(false);
        using var form = new MultipartFormDataContent();
        using var streamContent = new StreamContent(fileStream);
        streamContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(streamContent, "file", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl.TrimEnd('/')}/api/v1/proof-of-delivery/{shipmentId}/media")
        {
            Content = form
        };

        var token = await _tokenStore.GetAccessTokenAsync().ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw await BuildApiExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<PodMediaUploadResultDto>(body, JsonOptions)
               ?? throw new MobileApiException(500, "INVALID_RESPONSE", "Empty POD upload response.");
    }

    private async Task<T> SendAsync<T>(
        HttpMethod method,
        string path,
        object? payload,
        bool requiresAuth,
        CancellationToken cancellationToken)
    {
        using var response = await SendCoreAsync(method, path, payload, requiresAuth, allowRefresh: true, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw await BuildApiExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }

        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return default!;
        }

        var raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return default!;
        }

        return JsonSerializer.Deserialize<T>(raw, JsonOptions)
               ?? throw new MobileApiException(500, "DESERIALIZATION_ERROR", "Unexpected empty server response.");
    }

    private async Task SendNoContentAsync(HttpMethod method, string path, CancellationToken cancellationToken)
    {
        using var response = await SendCoreAsync(method, path, null, requiresAuth: true, allowRefresh: true, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw await BuildApiExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<HttpResponseMessage> SendCoreAsync(
        HttpMethod method,
        string path,
        object? payload,
        bool requiresAuth,
        bool allowRefresh,
        CancellationToken cancellationToken)
    {
        var baseUrl = await _tokenStore.GetBaseUrlAsync().ConfigureAwait(false);
        var url = $"{baseUrl.TrimEnd('/')}{path}";

        using var msg = new HttpRequestMessage(method, url);
        if (payload is not null)
        {
            msg.Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json");
        }

        if (requiresAuth)
        {
            var token = await _tokenStore.GetAccessTokenAsync().ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(token))
            {
                msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }

        var response = await _httpClient.SendAsync(msg, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Unauthorized && requiresAuth && allowRefresh)
        {
            var refreshed = await TryRefreshSingleFlightAsync(cancellationToken).ConfigureAwait(false);
            if (refreshed)
            {
                response.Dispose();
                return await SendCoreAsync(method, path, payload, requiresAuth, allowRefresh: false, cancellationToken).ConfigureAwait(false);
            }
        }

        return response;
    }

    private async Task<bool> TryRefreshSingleFlightAsync(CancellationToken cancellationToken)
    {
        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var refreshToken = await _tokenStore.GetRefreshTokenAsync().ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                return false;
            }

            var baseUrl = await _tokenStore.GetBaseUrlAsync().ConfigureAwait(false);
            using var msg = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl.TrimEnd('/')}/api/v1/auth/refresh")
            {
                Content = new StringContent(JsonSerializer.Serialize(new RefreshRequest(refreshToken), JsonOptions), Encoding.UTF8, "application/json")
            };

            using var response = await _httpClient.SendAsync(msg, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                await _tokenStore.ClearSessionAsync().ConfigureAwait(false);
                return false;
            }

            var raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var renewed = JsonSerializer.Deserialize<AuthTokenResponse>(raw, JsonOptions);
            if (renewed is null)
            {
                return false;
            }

            await _tokenStore.SaveSessionAsync(renewed).ConfigureAwait(false);
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private static async Task<MobileApiException> BuildApiExceptionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            var code = root.TryGetProperty("errorCode", out var c) ? c.GetString() ?? "API_ERROR" : "API_ERROR";
            var detail = root.TryGetProperty("detail", out var d) ? d.GetString() ?? response.ReasonPhrase ?? "Request failed"
                : root.TryGetProperty("title", out var t) ? t.GetString() ?? "Request failed"
                : response.ReasonPhrase ?? "Request failed";
            return new MobileApiException((int)response.StatusCode, code, detail);
        }
        catch
        {
            return new MobileApiException((int)response.StatusCode, "API_ERROR", string.IsNullOrWhiteSpace(raw) ? "Request failed." : raw);
        }
    }
}
