using Microsoft.EntityFrameworkCore;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Services;

internal static class ActorRoleLookup
{
    public static async Task<IReadOnlyCollection<string>> GetRoleNamesAsync(
        ShipFlowDbContext dbContext,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await dbContext.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(dbContext.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name ?? string.Empty)
            .Where(n => n != string.Empty)
            .ToListAsync(cancellationToken);
    }
}
