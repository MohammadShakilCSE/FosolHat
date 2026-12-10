using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Interfaces;

/// <summary>Loads and stores buyers' payment terms.</summary>
public interface ICreditTermsRepository
{
    /// <summary>The organization's terms, tracked for changes; null when it never had any (prepaid).</summary>
    Task<CreditTerms?> GetForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Every organization on credit terms.</summary>
    Task<List<CreditTerms>> ListOnCreditAsync(CancellationToken cancellationToken);

    void Add(CreditTerms terms);
}
