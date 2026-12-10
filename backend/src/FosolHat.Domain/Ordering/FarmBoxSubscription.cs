using FosolHat.Domain.Common;

namespace FosolHat.Domain.Ordering;

/// <summary>
/// An organization (usually a household) getting a <see cref="FarmBox"/> every week. When ops send a week's contents,
/// the farm-box job creates a draft <see cref="Order"/> with them, which members can still change or empty.
/// At most one per organization, and not together with a <see cref="StandingOrder"/> (one order per week).
/// </summary>
public class FarmBoxSubscription : Entity
{
    // Needed by EF Core to load subscriptions from the database.
    private FarmBoxSubscription()
    {
    }

    /// <param name="organizationId">The buyer organization.</param>
    /// <param name="farmBox">The box, which must be offered (<see cref="FarmBox.IsActive"/>).</param>
    /// <param name="userId">The member who subscribed.</param>
    /// <param name="now">The current time (UTC).</param>
    public FarmBoxSubscription(Guid organizationId, FarmBox farmBox, Guid userId, DateTimeOffset now)
    {
        OrganizationId = organizationId;
        CreatedAt = now;
        ChangeBox(farmBox, userId, now);
    }

    /// <summary>The buyer organization (Identity).</summary>
    public Guid OrganizationId { get; private set; }

    public Guid FarmBoxId { get; private set; }

    /// <summary>True while paused (e.g. away on holiday): no orders are created.</summary>
    public bool IsPaused { get; private set; }

    /// <summary>The member who last changed it. Orders created from it are recorded as started by this member.</summary>
    public Guid UpdatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Switches to another box (from the next order that isn't created yet). Throws <c>farm_box.inactive</c>.</summary>
    public void ChangeBox(FarmBox farmBox, Guid userId, DateTimeOffset now)
    {
        if (!farmBox.IsActive)
        {
            throw new BusinessRuleException("farm_box.inactive", "This box is no longer offered.");
        }

        FarmBoxId = farmBox.Id;
        UpdatedByUserId = userId;
        UpdatedAt = now;
    }

    /// <summary>Stops creating orders until <see cref="Resume"/>. Orders already created are not changed.</summary>
    public void Pause(Guid userId, DateTimeOffset now)
    {
        IsPaused = true;
        UpdatedByUserId = userId;
        UpdatedAt = now;
    }

    /// <summary>Starts creating orders again, from the next week whose box is sent and has no order yet.</summary>
    public void Resume(Guid userId, DateTimeOffset now)
    {
        IsPaused = false;
        UpdatedByUserId = userId;
        UpdatedAt = now;
    }
}
