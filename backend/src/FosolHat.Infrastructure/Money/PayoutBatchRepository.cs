using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Money;

public class PayoutBatchRepository : IPayoutBatchRepository
{
    private readonly MoneyDbContext _db;

    public PayoutBatchRepository(MoneyDbContext db)
    {
        _db = db;
    }

    public async Task<PayoutBatch?> GetByIdAsync(Guid batchId, CancellationToken cancellationToken)
    {
        return await _db.PayoutBatches.Include(b => b.Payouts).FirstOrDefaultAsync(b => b.Id == batchId, cancellationToken);
    }

    public async Task<List<PayoutBatch>> ListAsync(CancellationToken cancellationToken)
    {
        return await _db.PayoutBatches
            .AsNoTracking()
            .Include(b => b.Payouts)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsForCycleAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        return await _db.PayoutBatches.AnyAsync(b => b.CycleId == cycleId, cancellationToken);
    }

    public async Task<PayoutBatch?> FindForCycleAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        return await _db.PayoutBatches
            .AsNoTracking()
            .Include(b => b.Payouts)
            .FirstOrDefaultAsync(b => b.CycleId == cycleId, cancellationToken);
    }

    public void Add(PayoutBatch batch)
    {
        _db.PayoutBatches.Add(batch);
    }

    public void Remove(PayoutBatch batch)
    {
        _db.PayoutBatches.Remove(batch);
    }
}
