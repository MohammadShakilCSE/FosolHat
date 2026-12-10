using FosolHat.Domain.Support;

namespace FosolHat.Application.Support.Interfaces;

/// <summary>Reads and adds complaints.</summary>
public interface IComplaintRepository
{
    /// <summary>The complaint (tracked, so changes are saved), or null.</summary>
    Task<Complaint?> GetByIdAsync(Guid complaintId, CancellationToken cancellationToken);

    /// <summary>One organization's complaints, newest first, at most 100.</summary>
    Task<List<Complaint>> ListForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>All complaints, optionally one status; open ones oldest first (first come, first served), others newest first. At most 200.</summary>
    Task<List<Complaint>> ListAsync(ComplaintStatus? status, CancellationToken cancellationToken);

    /// <summary>Complaints about these deliveries (to mark products already reported).</summary>
    Task<List<Complaint>> ListForDeliveriesAsync(IReadOnlyCollection<Guid> deliveryIds, CancellationToken cancellationToken);

    /// <summary>Complaints reported at or after <paramref name="from"/> and before <paramref name="toExclusive"/> (read-only).</summary>
    Task<List<Complaint>> ListCreatedBetweenAsync(DateTimeOffset from, DateTimeOffset toExclusive, CancellationToken cancellationToken);

    /// <summary>True when the delivery already has a complaint about this product.</summary>
    Task<bool> ExistsAsync(Guid deliveryId, Guid productId, CancellationToken cancellationToken);

    void Add(Complaint complaint);
}
