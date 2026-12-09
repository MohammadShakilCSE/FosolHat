using System.ComponentModel.DataAnnotations;
using FosolHat.Application.Common;
using FosolHat.Domain.Supply;

namespace FosolHat.Application.Supply.Dtos;

/// <summary>A village hub with its agents.</summary>
/// <param name="Id">Hub id.</param>
/// <param name="Name">Hub name.</param>
/// <param name="Area">Where it is: village, upazila and district.</param>
/// <param name="IsActive">False when the hub is closed.</param>
/// <param name="FarmerCount">How many active farmers supply it.</param>
/// <param name="Agents">The hub agents who work here.</param>
/// <param name="CreatedAt">When it was created (UTC).</param>
/// <param name="UpdatedAt">When it last changed (UTC).</param>
public record HubDto(
    Guid Id, string Name, string Area, bool IsActive, int FarmerCount, List<HubAgentDto> Agents, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    /// <param name="hub">The hub.</param>
    /// <param name="farmerCount">Its number of active farmers.</param>
    /// <param name="users">The agents' user accounts, to show their phone numbers (missing ones are shown without).</param>
    public static HubDto From(Hub hub, int farmerCount, List<UserInfo> users)
    {
        var agents = new List<HubAgentDto>();
        foreach (var agent in hub.Agents.OrderBy(a => a.AddedAt))
        {
            var user = users.Find(u => u.Id == agent.UserId);
            agents.Add(new HubAgentDto(agent.UserId, user?.PhoneNumber, agent.AddedAt));
        }

        return new HubDto(hub.Id, hub.Name, hub.Area, hub.IsActive, farmerCount, agents, hub.CreatedAt, hub.UpdatedAt);
    }
}

/// <summary>A hub agent working at a hub.</summary>
/// <param name="UserId">The agent's user id.</param>
/// <param name="PhoneNumber">The agent's phone number, or null if the account no longer exists.</param>
/// <param name="AddedAt">When they were added to the hub (UTC).</param>
public record HubAgentDto(Guid UserId, string? PhoneNumber, DateTimeOffset AddedAt);

/// <summary>Body for creating or changing a hub.</summary>
/// <param name="Name">Hub name, 2 to 100 characters. Unique.</param>
/// <param name="Area">Where it is (village, upazila, district), 2 to 200 characters.</param>
public record SaveHubRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [Required, StringLength(200, MinimumLength = 2)] string Area);

/// <summary>Body for adding a hub agent.</summary>
/// <param name="PhoneNumber">The agent's mobile number. They need an account with the HubAgent role.</param>
public record AddHubAgentRequest([Required][BangladeshMobileNumber] string PhoneNumber);
