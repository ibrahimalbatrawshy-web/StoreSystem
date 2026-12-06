using Microsoft.Extensions.Logging;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Common.Exceptions;

namespace StoreManagement.Persistence.Application.Services;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public sealed class RoleBasedAuthorizationAttribute : Attribute
{
    public RoleBasedAuthorizationAttribute(AppRole minimumRole)
    {
        MinimumRole = minimumRole;
    }

    public AppRole MinimumRole { get; }
}

public sealed class AuthorizationService : IAuthorizationService
{
    private readonly ILogger<AuthorizationService> _logger;

    public AuthorizationService(ILogger<AuthorizationService> logger)
    {
        _logger = logger;
    }

    public string CurrentUserName { get; private set; } = "Admin";
    public AppRole CurrentRole { get; private set; } = AppRole.Admin;

    public void SetCurrentUser(string userName, AppRole role)
    {
        CurrentUserName = string.IsNullOrWhiteSpace(userName) ? "User" : userName.Trim();
        CurrentRole = role;
        _logger.LogInformation("Active user context changed to {User} ({Role})", CurrentUserName, CurrentRole);
    }

    public bool IsInRole(AppRole minimumRole) => CurrentRole >= minimumRole;

    public void EnsureRole(AppRole minimumRole, string actionName)
    {
        if (IsInRole(minimumRole)) return;

        _logger.LogWarning("Authorization denied for {User} ({Role}) attempting {Action} (requires {Required})",
            CurrentUserName, CurrentRole, actionName, minimumRole);
        throw new UnauthorizedActionException(actionName);
    }
}
