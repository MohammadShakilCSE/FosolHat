using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Money;

public class LedgerRepository : ILedgerRepository
{
    private readonly MoneyDbContext _db;

    public LedgerRepository(MoneyDbContext db)
    {
        _db = db;
    }

    public async Task<decimal> GetBalanceAsync(LedgerAccount account, Guid ownerId, CancellationToken cancellationToken)
    {
        return await _db.Set<LedgerEntry>()
            .Where(e => e.Account == account && e.OwnerId == ownerId)
            .SumAsync(e => e.Amount, cancellationToken);
    }

    public async Task<Dictionary<Guid, decimal>> ListBalancesAsync(LedgerAccount account, CancellationToken cancellationToken)
    {
        var balances = await _db.Set<LedgerEntry>()
            .Where(e => e.Account == account && e.OwnerId != null)
            .GroupBy(e => e.OwnerId!.Value)
            .Select(group => new { OwnerId = group.Key, Balance = group.Sum(e => e.Amount) })
            .ToListAsync(cancellationToken);

        return balances.ToDictionary(b => b.OwnerId, b => b.Balance);
    }

    public async Task<List<Journal>> ListJournalsAsync(LedgerAccount account, Guid ownerId, int limit, CancellationToken cancellationToken)
    {
        return await _db.Journals
            .AsNoTracking()
            .Include(j => j.Entries)
            .Where(j => j.Entries.Any(e => e.Account == account && e.OwnerId == ownerId))
            .OrderByDescending(j => j.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<HashSet<Guid>> ListExistingReferencesAsync(
        JournalType type, IReadOnlyCollection<Guid> referenceIds, CancellationToken cancellationToken)
    {
        var existing = await _db.Journals
            .Where(j => j.Type == type && j.ReferenceId != null && referenceIds.Contains(j.ReferenceId.Value))
            .Select(j => j.ReferenceId!.Value)
            .ToListAsync(cancellationToken);

        return existing.ToHashSet();
    }

    public async Task<decimal> GetBalanceBeforeAsync(
        LedgerAccount account, Guid ownerId, DateTimeOffset before, CancellationToken cancellationToken)
    {
        return await _db.Journals
            .Where(j => j.CreatedAt < before)
            .SelectMany(j => j.Entries)
            .Where(e => e.Account == account && e.OwnerId == ownerId)
            .SumAsync(e => e.Amount, cancellationToken);
    }

    public async Task<List<Journal>> ListJournalsBetweenAsync(
        LedgerAccount account, Guid ownerId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        return await _db.Journals
            .AsNoTracking()
            .Include(j => j.Entries)
            .Where(j => j.CreatedAt >= from && j.CreatedAt < to)
            .Where(j => j.Entries.Any(e => e.Account == account && e.OwnerId == ownerId))
            .OrderBy(j => j.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<decimal> GetMoneyInSinceAsync(
        LedgerAccount account, Guid ownerId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        return await _db.Journals
            .Where(j => j.CreatedAt >= since)
            .SelectMany(j => j.Entries)
            .Where(e => e.Account == account && e.OwnerId == ownerId && e.Amount > 0)
            .SumAsync(e => e.Amount, cancellationToken);
    }

    public void Add(Journal journal)
    {
        _db.Journals.Add(journal);
    }
}
