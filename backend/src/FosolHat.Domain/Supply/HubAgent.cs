using FosolHat.Domain.Common;

namespace FosolHat.Domain.Supply;

/// <summary>A hub agent working at a <see cref="Hub"/>. Created and removed only through the hub.</summary>
public class HubAgent : Entity
{
    // Needed by EF Core to load agents from the database.
    private HubAgent()
    {
    }

    // Internal: only Hub adds its agents.
    internal HubAgent(Guid userId, DateTimeOffset now)
    {
        UserId = userId;
        AddedAt = now;
    }

    /// <summary>The agent's user (Identity), with the HubAgent role.</summary>
    public Guid UserId { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }
}
