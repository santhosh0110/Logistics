namespace ShipFlow.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    string? UserType { get; }
    bool HasAllBranchAccess { get; }
    IReadOnlyList<Guid> BranchIds { get; }
    IReadOnlyList<string> Permissions { get; }
}
