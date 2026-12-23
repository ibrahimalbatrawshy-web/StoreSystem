namespace StoreManagement.Domain.Security;

public enum UserStatus : short
{
    Active = 1,
    Locked = 2,
    Disabled = 3
}

public enum PermissionEffect : short
{
    Allow = 1,
    Deny = 2
}
