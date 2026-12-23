using StoreManagement.Persistence.Application.Interfaces;
namespace StoreManagement.Persistence.Tests;

internal sealed class TestManager : IAuthorizationService
{
    public static TestManager Instance { get; } = new();
    public string CurrentUserName => "admin";
    public long CurrentUserId => 1;
    public AppRole CurrentRole => AppRole.Admin;
    public bool IsInRole(AppRole minimumRole) => CurrentRole >= minimumRole;
    public void EnsureRole(AppRole minimumRole, string actionName)
    {
        if (!IsInRole(minimumRole)) throw new UnauthorizedAccessException(actionName);
    }
}
