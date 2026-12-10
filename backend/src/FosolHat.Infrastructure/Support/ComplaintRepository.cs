using FosolHat.Application.Support.Interfaces;
using FosolHat.Domain.Support;
using Microsoft.EntityFrameworkCore;

namespace FosolHat.Infrastructure.Support;

public class ComplaintRepository : IComplaintRepository
{
    private readonly SupportDbContext _db;

    public ComplaintRepository(SupportDbContext db)
    {
        _db = db;
    }

    public Task<Complaint?> GetByIdAsync(Guid complaintId, CancellationToken cancellationToken)
    {
        return _db.Complaints.FirstOrDefaultAsync(c => c.Id == complaintId, cancellationToken);
    }

    public Task<List<Complaint>> ListForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        return _db.Complaints
            .AsNoTracking()
            .Where(c => c.OrganizationId == organizationId)
            .OrderByDescending(c => c.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);
    }

    public Task<List<Complaint>> ListCreatedBetweenAsync(DateTimeOffset from, DateTimeOffset toExclusive, CancellationToken cancellationToken)
    {
        return _db.Complaints
            .AsNoTracking()
            .Where(c => c.CreatedAt >= from && c.CreatedAt < toExclusive)
            .ToListAsync(cancellationToken);
    }

    public Task<List<Complaint>> ListAsync(ComplaintStatus? status, CancellationToken cancellationToken)
    {
        var query = _db.Complaints.AsNoTracking();
        if (status != null)
        {
            query = query.Where(c => c.Status == status);
        }

        // Open complaints are handled first come, first served; resolved ones are looked up newest first.
        if (status == ComplaintStatus.Open)
        {
            query = query.OrderBy(c => c.CreatedAt);
        }
        else
        {
            query = query.OrderByDescending(c => c.CreatedAt);
        }

        return query.Take(200).ToListAsync(cancellationToken);
    }

    public Task<List<Complaint>> ListForDeliveriesAsync(IReadOnlyCollection<Guid> deliveryIds, CancellationToken cancellationToken)
    {
        return _db.Complaints.AsNoTracking().Where(c => deliveryIds.Contains(c.DeliveryId)).ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid deliveryId, Guid productId, CancellationToken cancellationToken)
    {
        return _db.Complaints.AnyAsync(c => c.DeliveryId == deliveryId && c.ProductId == productId, cancellationToken);
    }

    public void Add(Complaint complaint)
    {
        _db.Complaints.Add(complaint);
    }
}
