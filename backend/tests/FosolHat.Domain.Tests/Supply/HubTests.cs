using FosolHat.Domain.Common;
using FosolHat.Domain.Supply;
using Xunit;

namespace FosolHat.Domain.Tests.Supply;

public class HubTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_new_hub_is_open_and_has_no_agents()
    {
        var hub = new Hub("Savar hub", "Savar, Dhaka", Now);

        Assert.True(hub.IsActive);
        Assert.Empty(hub.Agents);
    }

    [Fact]
    public void AddAgent_adds_them_once()
    {
        var hub = new Hub("Savar hub", "Savar, Dhaka", Now);
        var agentId = Guid.NewGuid();

        hub.AddAgent(agentId, Now);
        var exception = Assert.Throws<BusinessRuleException>(() => hub.AddAgent(agentId, Now));

        Assert.Equal("hub.already_agent", exception.Code);
        Assert.Equal(agentId, Assert.Single(hub.Agents).UserId);
    }

    [Fact]
    public void RemoveAgent_removes_them_and_refuses_someone_who_isnt_there()
    {
        var hub = new Hub("Savar hub", "Savar, Dhaka", Now);
        var agentId = Guid.NewGuid();
        hub.AddAgent(agentId, Now);

        hub.RemoveAgent(agentId, Now.AddDays(1));
        var exception = Assert.Throws<BusinessRuleException>(() => hub.RemoveAgent(agentId, Now));

        Assert.Empty(hub.Agents);
        Assert.Equal("hub.not_agent", exception.Code);
    }

    [Fact]
    public void Deactivate_and_activate()
    {
        var hub = new Hub("Savar hub", "Savar, Dhaka", Now);

        hub.Deactivate(Now.AddDays(1));
        Assert.False(hub.IsActive);

        hub.Activate(Now.AddDays(2));
        Assert.True(hub.IsActive);
        Assert.Equal(Now.AddDays(2), hub.UpdatedAt);
    }
}
