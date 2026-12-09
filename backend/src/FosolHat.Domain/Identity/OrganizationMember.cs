using FosolHat.Domain.Common;

namespace FosolHat.Domain.Identity;

/// <summary>A user who belongs to an <see cref="Organization"/>. Created and removed only through the organization.</summary>
public class OrganizationMember : Entity
{
    // Needed by EF Core to load members from the database.
    private OrganizationMember()
    {
    }

    // Internal: only Organization adds its members.
    internal OrganizationMember(Guid userId, OrganizationRole role, DateTimeOffset now)
    {
        UserId = userId;
        Role = role;
        AddedAt = now;
    }

    public Guid UserId { get; private set; }
    public OrganizationRole Role { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }
}
