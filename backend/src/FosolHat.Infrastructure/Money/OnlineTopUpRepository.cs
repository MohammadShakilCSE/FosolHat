using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Money;

public class OnlineTopUpRepository : IOnlineTopUpRepository
{
    private readonly MoneyDbContext _db;

    public OnlineTopUpRepository(MoneyDbContext db)
    {
        _db = db;
    }

    public async Task<OnlineTopUp?> GetByIdAsync(Guid topUpId, CancellationToken cancellationToken)
    {
        return await _db.OnlineTopUps.FirstOrDefaultAsync(t => t.Id == topUpId, cancellationToken);
    }

    public async Task<List<OnlineTopUp>> ListPendingAsync(DateTimeOffset startedBefore, CancellationToken cancellationToken)
    {
        return await _db.OnlineTopUps
            .Where(t => t.Status == OnlineTopUpStatus.Pending && t.CreatedAt < startedBefore)
            .OrderBy(t => t.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<OnlineTopUp>> ListAsync(OnlineTopUpStatus? status, CancellationToken cancellationToken)
    {
        var query = _db.OnlineTopUps.AsNoTracking();
        if (status != null)
        {
            query = query.Where(t => t.Status == status);
        }

        return await query.OrderByDescending(t => t.CreatedAt).Take(200).ToListAsync(cancellationToken);
    }

    public void Add(OnlineTopUp topUp)
    {
        _db.OnlineTopUps.Add(topUp);
    }
}
