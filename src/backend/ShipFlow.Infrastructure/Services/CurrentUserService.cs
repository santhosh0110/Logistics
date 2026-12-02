using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using ShipFlow.Application.Common.Interfaces;

namespace ShipFlow.Infrastructure.Services;

public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId
    {
        get
        {
            var raw = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? _httpContextAccessor.HttpContext?.User.FindFirstValue("sub");
            return Guid.TryParse(raw, out var userId) ? userId : null;
        }
    }

    public string? Email =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Email);

    public string? UserType =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue("user_type");

    public bool HasAllBranchAccess =>
        bool.TryParse(_httpContextAccessor.HttpContext?.User.FindFirstValue("all_branches"), out var all) && all;

    public IReadOnlyList<Guid> BranchIds
    {
        get
        {
            var claims = _httpContextAccessor.HttpContext?.User.FindAll("branch_id") ?? [];
            return claims
                .Select(c => Guid.TryParse(c.Value, out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToArray();
        }
    }

    public IReadOnlyList<string> Permissions =>
        (_httpContextAccessor.HttpContext?.User.FindAll("permission") ?? [])
        .Select(c => c.Value)
        .ToArray();
}
