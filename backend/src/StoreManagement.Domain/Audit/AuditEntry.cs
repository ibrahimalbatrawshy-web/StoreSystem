namespace StoreManagement.Domain.Audit;

public sealed class AuditEntry
{
    private AuditEntry() { }

    public AuditEntry(
        string entityName,
        string action,
        string? entityId = null,
        long? userId = null,
        string? oldValuesJson = null,
        string? newValuesJson = null,
        string? correlationId = null,
        string? ipAddress = null,
        string? machineName = null)
    {
        EntityName = Require(entityName, nameof(entityName), 150);
        Action = Require(action, nameof(action), 50);
        EntityId = entityId;
        UserId = userId;
        OldValuesJson = oldValuesJson;
        NewValuesJson = newValuesJson;
        CorrelationId = correlationId;
        OccurredAtUtc = DateTime.UtcNow;
        IpAddress = ipAddress;
        MachineName = machineName;
    }

    public long Id { get; private set; }
    public string EntityName { get; private set; } = null!;
    public string Action { get; private set; } = null!;
    public string? EntityId { get; private set; }
    public long? UserId { get; private set; }
    public string? OldValuesJson { get; private set; }
    public string? NewValuesJson { get; private set; }
    public string? CorrelationId { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }
    public string? IpAddress { get; private set; }
    public string? MachineName { get; private set; }

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Value is required.", parameter)
            : value.Trim().Length > maxLength
                ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter)
                : value.Trim();
}
