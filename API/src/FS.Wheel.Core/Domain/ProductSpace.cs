namespace FS.Wheel.Core.Domain;

public sealed class ProductSpace
{
    private ProductSpace()
    {
    }

    public ProductSpace(
        Guid id,
        string name,
        string slug,
        DateTimeOffset createdAtUtc,
        Guid? creatorUserId = null)
    {
        Id = DomainGuard.NotEmpty(id, nameof(id));
        CreatorUserId = creatorUserId;
        Name = ProductSpaceNaming.NormalizeName(name);
        Slug = DomainGuard.Required(slug, 80, nameof(slug));
        CreatedAtUtc = DomainGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        UpdatedAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid? CreatorUserId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Slug { get; private set; } = string.Empty;

    public bool IsArchived { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public bool Rename(string name, DateTimeOffset updatedAtUtc)
    {
        var normalizedName = ProductSpaceNaming.NormalizeName(name);
        if (Name.Equals(normalizedName, StringComparison.Ordinal))
        {
            return false;
        }

        Name = normalizedName;
        UpdatedAtUtc = DomainGuard.Utc(updatedAtUtc, nameof(updatedAtUtc));
        return true;
    }

    public bool Archive(DateTimeOffset updatedAtUtc)
    {
        if (IsArchived)
        {
            return false;
        }

        IsArchived = true;
        UpdatedAtUtc = DomainGuard.Utc(updatedAtUtc, nameof(updatedAtUtc));
        return true;
    }
}
