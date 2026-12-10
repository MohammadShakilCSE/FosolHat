using FosolHat.Application.Money.Dtos;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Services;

/// <summary>Ops: see the online top-ups buyers made, to answer "I paid but my wallet didn't change".</summary>
public interface IAdminOnlineTopUpService
{
    /// <summary>The latest 200 online top-ups, newest first, optionally only one status.</summary>
    Task<List<AdminOnlineTopUpDto>> ListAsync(OnlineTopUpStatus? status, CancellationToken cancellationToken);
}
