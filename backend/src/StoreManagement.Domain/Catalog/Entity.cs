namespace StoreManagement.Domain.Catalog;

public abstract class Entity
{
    public long Id { get; protected set; }
    public DateTime CreatedAtUtc { get; protected set; } = DateTime.UtcNow;
    public long? CreatedByUserId { get; protected set; }
    public DateTime? ModifiedAtUtc { get; protected set; }
    public long? ModifiedByUserId { get; protected set; }
    public bool IsActive { get; protected set; } = true;
    public byte[] RowVersion { get; private set; } = [];

    public void Deactivate(long? modifiedByUserId = null)
    {
        IsActive = false;
        ModifiedAtUtc = DateTime.UtcNow;
        ModifiedByUserId = modifiedByUserId;
    }
}
