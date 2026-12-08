namespace FosolHat.Domain.Common;

/// <summary>
/// Base class for every database entity: gives it a <see cref="Guid"/> id created in C#.
/// </summary>
public abstract class Entity
{
    // Version 7 GUIDs start with a timestamp, so new rows are added at the end of the index (fast inserts),
    // and the id is known before saving (the future offline field app can create ids itself).
    public Guid Id { get; protected set; } = Guid.CreateVersion7();
}
