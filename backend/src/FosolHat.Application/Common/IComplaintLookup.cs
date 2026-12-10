namespace FosolHat.Application.Common;

/// <summary>
/// Resolved complaints, for business areas other than Support (Money: credit the wallet; Notifications: tell the buyer).
/// Implemented by the Support area in Infrastructure.
/// </summary>
public interface IComplaintLookup
{
    /// <summary>Complaints credited or rejected at or after <paramref name="resolvedSince"/>, oldest first.</summary>
    Task<List<ResolvedComplaintInfo>> ListResolvedAsync(DateTimeOffset resolvedSince, CancellationToken cancellationToken);
}

/// <summary>A resolved complaint, as other business areas see it.</summary>
/// <param name="ComplaintId">Complaint id.</param>
/// <param name="OrganizationId">The buyer organization.</param>
/// <param name="IsCredited">True = money back to the wallet; false = rejected.</param>
/// <param name="CreditAmount">The money given back (BDT), or null when rejected.</param>
/// <param name="ProductNameBn">The product, in Bangla.</param>
/// <param name="ProductNameEn">The product, in English.</param>
/// <param name="ResolvedAt">When ops decided (UTC).</param>
public record ResolvedComplaintInfo(
    Guid ComplaintId,
    Guid OrganizationId,
    bool IsCredited,
    decimal? CreditAmount,
    string ProductNameBn,
    string ProductNameEn,
    DateTimeOffset ResolvedAt);
