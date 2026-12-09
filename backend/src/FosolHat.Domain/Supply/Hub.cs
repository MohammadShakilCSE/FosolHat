using FosolHat.Domain.Common;

namespace FosolHat.Domain.Supply;

/// <summary>
/// A village collection point: farmers nearby bring their harvest here, where it is weighed, graded and packed.
/// Hub agents (users with the HubAgent role) work at one hub and look after its farmers.
/// </summary>
public class Hub : Entity
{
    private readonly List<HubAgent> _agents = new();

    // Needed by EF Core to load hubs from the database.
    private Hub()
    {
        Name = "";
        Area = "";
    }

    /// <param name="name">Hub name, e.g. "Savar hub".</param>
    /// <param name="area">Where it is: village, upazila and district.</param>
    /// <param name="now">The current time (UTC).</param>
    public Hub(string name, string area, DateTimeOffset now)
    {
        Name = name;
        Area = area;
        IsActive = true;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public string Name { get; private set; }

    /// <summary>Where it is: village, upazila and district.</summary>
    public string Area { get; private set; }

    /// <summary>False when the hub is closed: no new farmers can be registered there.</summary>
    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The hub agents who work here.</summary>
    public IReadOnlyList<HubAgent> Agents => _agents;

    public void ChangeDetails(string name, string area, DateTimeOffset now)
    {
        Name = name;
        Area = area;
        UpdatedAt = now;
    }

    /// <summary>Closes the hub. Its farmers stay, so their history is kept.</summary>
    public void Deactivate(DateTimeOffset now)
    {
        IsActive = false;
        UpdatedAt = now;
    }

    public void Activate(DateTimeOffset now)
    {
        IsActive = true;
        UpdatedAt = now;
    }

    /// <summary>Adds a hub agent (an Identity user with the HubAgent role; the service checks the role).</summary>
    public void AddAgent(Guid userId, DateTimeOffset now)
    {
        if (_agents.Exists(agent => agent.UserId == userId))
        {
            throw new BusinessRuleException("hub.already_agent", "This person already works at this hub.");
        }

        _agents.Add(new HubAgent(userId, now));
        UpdatedAt = now;
    }

    public void RemoveAgent(Guid userId, DateTimeOffset now)
    {
        var agent = _agents.Find(a => a.UserId == userId);
        if (agent == null)
        {
            throw new BusinessRuleException("hub.not_agent", "This person doesn't work at this hub.");
        }

        _agents.Remove(agent);
        UpdatedAt = now;
    }
}
