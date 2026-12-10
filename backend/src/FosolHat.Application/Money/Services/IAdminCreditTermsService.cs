using FosolHat.Application.Money.Dtos;

namespace FosolHat.Application.Money.Services;

/// <summary>Ops: set a buyer's payment terms (prepaid, or credit with a limit and payment days).</summary>
public interface IAdminCreditTermsService
{
    /// <summary>
    /// Sets the terms and returns them. Throws NotFoundException (organization.not_found) and BusinessRuleException
    /// (credit_terms.invalid_limit, credit_terms.invalid_payment_days).
    /// </summary>
    Task<CreditTermsDto> SetAsync(Guid organizationId, SetCreditTermsRequest request, CancellationToken cancellationToken);
}
