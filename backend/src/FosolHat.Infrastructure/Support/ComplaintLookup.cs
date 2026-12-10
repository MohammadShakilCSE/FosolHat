using FosolHat.Application.Common;
using FosolHat.Domain.Support;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Support;

// The Support area answers other areas' questions about complaints here, so they never need Support's code or tables.
public class ComplaintLookup : IComplaintLookup
{
    private readonly SupportDbContext _db;

    public ComplaintLookup(SupportDbContext db)
    {
        _db = db;
    }

    public async Task<List<ResolvedComplaintInfo>> ListResolvedAsync(DateTimeOffset resolvedSince, CancellationToken cancellationToken)
    {
        var complaints = await _db.Complaints
            .AsNoTracking()
            .Where(c => c.Status != ComplaintStatus.Open && c.ResolvedAt >= resolvedSince)
            .OrderBy(c => c.ResolvedAt)
            .ToListAsync(cancellationToken);

        var result = new List<ResolvedComplaintInfo>();
        foreach (var complaint in complaints)
        {
            result.Add(new ResolvedComplaintInfo(
                complaint.Id,
                complaint.OrganizationId,
                complaint.Status == ComplaintStatus.Credited,
                complaint.CreditAmount,
                complaint.ProductNameBn,
                complaint.ProductNameEn,
                complaint.ResolvedAt!.Value));
        }

        return result;
    }
}
