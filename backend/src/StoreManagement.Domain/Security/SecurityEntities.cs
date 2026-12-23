using StoreManagement.Domain.Catalog;

namespace StoreManagement.Domain.Security;

public sealed class User : Entity
{
    private User() { }

    public User(string userName, string displayName, string passwordHash, string? email = null)
    {
        UserName = Require(userName, nameof(userName), 50);
        DisplayName = Require(displayName, nameof(displayName), 150);
        PasswordHash = Require(passwordHash, nameof(passwordHash), 500);
        Email = email;
        Status = UserStatus.Active;
    }

    public string UserName { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public string? Email { get; private set; }
    public string PasswordHash { get; private set; } = null!;
    public UserStatus Status { get; private set; }
    public DateTime? LastLoginAtUtc { get; private set; }
    public int FailedLoginAttempts { get; private set; }
    public ICollection<UserRole> UserRoles { get; } = new List<UserRole>();

    public void SetPasswordHash(string value)
    {
        PasswordHash = Require(value, nameof(value), 500);
        FailedLoginAttempts = 0;
        ModifiedAtUtc = DateTime.UtcNow;
    }

    public void RecordLogin(bool accepted)
    {
        ModifiedAtUtc = DateTime.UtcNow;
        if (accepted) LastLoginAtUtc = ModifiedAtUtc;
        FailedLoginAttempts = accepted ? 0 : FailedLoginAttempts + 1;
    }

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value is required.", parameter)
            : value.Trim().Length > maxLength
                ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter)
                : value.Trim();
}

public sealed class Role : Entity
{
    private Role() { }

    public Role(string code, string name, bool isSystemRole = false, string? nameAr = null)
    {
        Code = Require(code, nameof(code), 50);
        Name = Require(name, nameof(name), 100);
        IsSystemRole = isSystemRole;
        NameAr = nameAr;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public bool IsSystemRole { get; private set; }
    public ICollection<UserRole> UserRoles { get; } = new List<UserRole>();
    public ICollection<RolePermission> RolePermissions { get; } = new List<RolePermission>();

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value is required.", parameter)
            : value.Trim().Length > maxLength
                ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter)
                : value.Trim();
}

public sealed class Permission : Entity
{
    private Permission() { }

    public Permission(string code, string name, string? module = null, string? nameAr = null)
    {
        Code = Require(code, nameof(code), 100);
        Name = Require(name, nameof(name), 150);
        Module = module;
        NameAr = nameAr;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public string? Module { get; private set; }
    public ICollection<RolePermission> RolePermissions { get; } = new List<RolePermission>();

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value is required.", parameter)
            : value.Trim().Length > maxLength
                ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter)
                : value.Trim();
}

public sealed class UserRole
{
    private UserRole() { }

    public UserRole(User user, Role role, long assignedBy) : this(user.Id, role.Id, assignedBy)
    {
        User = user;
        Role = role;
    }

    public UserRole(long userId, long roleId, long? assignedByUserId = null)
    {
        UserId = userId;
        RoleId = roleId;
        AssignedAtUtc = DateTime.UtcNow;
        AssignedByUserId = assignedByUserId;
    }

    public long UserId { get; private set; }
    public User User { get; private set; } = null!;
    public long RoleId { get; private set; }
    public Role Role { get; private set; } = null!;
    public DateTime AssignedAtUtc { get; private set; }
    public long? AssignedByUserId { get; private set; }
}

public sealed class RolePermission
{
    private RolePermission() { }

    public RolePermission(long roleId, long permissionId, PermissionEffect effect = PermissionEffect.Allow)
    {
        RoleId = roleId;
        PermissionId = permissionId;
        Effect = effect;
    }

    public long RoleId { get; private set; }
    public Role Role { get; private set; } = null!;
    public long PermissionId { get; private set; }
    public Permission Permission { get; private set; } = null!;
    public PermissionEffect Effect { get; private set; }
}
