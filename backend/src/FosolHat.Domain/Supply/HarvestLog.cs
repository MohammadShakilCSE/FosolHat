using FosolHat.Domain.Common;

namespace FosolHat.Domain.Supply;

/// <summary>
/// One weighing on harvest day: how much of an <see cref="Allocation"/>'s product the farmer brought, and its grade.
/// <b>Append-only:</b> a log is never changed or deleted. A correction is a new log that replaces it.
/// Created only through <see cref="Allocation.LogHarvest"/>.
/// </summary>
public class HarvestLog : Entity
{
    // Needed by EF Core to load logs from the database.
    private HarvestLog()
    {
    }

    // Internal: only Allocation creates logs. The id comes from the field app, so a resent log isn't saved twice.
    internal HarvestLog(
        Guid id, decimal quantity, HarvestGrade grade, Guid? replacesHarvestLogId, string? note, Guid loggedByUserId, DateTimeOffset now)
    {
        Id = id;
        Quantity = quantity;
        Grade = grade;
        ReplacesHarvestLogId = replacesHarvestLogId;
        Note = note;
        LoggedByUserId = loggedByUserId;
        LoggedAt = now;
    }

    /// <summary>Units weighed (Kg) or counted (pieces, dozens).</summary>
    public decimal Quantity { get; private set; }

    public HarvestGrade Grade { get; private set; }

    /// <summary>The earlier log this one corrects (that one no longer counts), or null.</summary>
    public Guid? ReplacesHarvestLogId { get; private set; }

    /// <summary>Optional note from the agent.</summary>
    public string? Note { get; private set; }

    /// <summary>The hub agent who logged it (Identity user).</summary>
    public Guid LoggedByUserId { get; private set; }

    public DateTimeOffset LoggedAt { get; private set; }
}
