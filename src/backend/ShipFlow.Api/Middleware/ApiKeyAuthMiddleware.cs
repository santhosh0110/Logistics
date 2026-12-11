using System.Security.Claims;
using ShipFlow.Application.Global;

namespace ShipFlow.Api.Middleware;

public sealed class ApiKeyAuthMiddleware
{
    private readonly RequestDelegate _next;

    public ApiKeyAuthMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IApiKeyService apiKeyService)
    {
        if (context.User.Identity?.IsAuthenticated != true &&
            context.Request.Headers.TryGetValue("X-Api-Key", out var headerValues))
        {
            var rawKey = headerValues.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(rawKey))
            {
                var validated = await apiKeyService.ValidateKeyAsync(rawKey, context.RequestAborted);
                if (validated is not null)
                {
                    var claims = new List<Claim>
                    {
                        new(ClaimTypes.NameIdentifier, Guid.Empty.ToString()),
                        new("company_id", validated.Value.CompanyId.ToString()),
                        new("portal_scope", "ApiKey"),
                        new("user_type", "API_KEY")
                    };

                    foreach (var scope in validated.Value.Scopes)
                    {
                        claims.Add(new Claim("permission", scope));
                    }

                    var identity = new ClaimsIdentity(claims, "ApiKey");
                    context.User = new ClaimsPrincipal(identity);
                }
            }
        }

        await _next(context);
    }
}
