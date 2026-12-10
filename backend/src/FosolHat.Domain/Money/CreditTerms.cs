using FosolHat.Domain.Common;

namespace FosolHat.Domain.Money;

/// <summary>
/// A buyer organization's payment terms, set by ops. Organizations without a row are <see cref="PaymentTerms.Prepaid"/>.
/// Credit buyers may owe up to <see cref="CreditLimit"/> and get a weekly invoice due <see cref="PaymentDays"/> days after it is issued.
/// </summary>
public class CreditTerms : Entity
{
    /// <summary>Largest credit limit ops can give (BDT).</summary>
    public const decimal MaxCreditLimit = 1_000_000m;

    /// <summary>Longest time to pay an invoice (days).</summary>
    public const int MaxPaymentDays = 60;

    // Needed by EF Core to load terms from the database.
    private CreditTerms()
    {
    }

    /// <summary>New terms for an organization: prepaid until <see cref="Change"/> is called.</summary>
    public CreditTerms(Guid organizationId)
    {
        OrganizationId = organizationId;
        Terms = PaymentTerms.Prepaid;
    }

    public Guid OrganizationId { get; private set; }
    public PaymentTerms Terms { get; private set; }

    /// <summary>How much the buyer may owe (BDT). 0 for prepaid buyers.</summary>
    public decimal CreditLimit { get; private set; }

    /// <summary>Days to pay an invoice after it is issued. 0 for prepaid buyers.</summary>
    public int PaymentDays { get; private set; }

    /// <summary>The ops user who last changed the terms.</summary>
    public Guid? UpdatedByUserId { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>Sets new terms. For credit: a limit above 0 (at most 1,000,000, 2 decimals) and 1–60 payment days.</summary>
    public void Change(PaymentTerms terms, decimal creditLimit, int paymentDays, Guid userId, DateTimeOffset now)
    {
        if (terms == PaymentTerms.Credit)
        {
            if (creditLimit <= 0 || creditLimit > MaxCreditLimit || decimal.Round(creditLimit, 2) != creditLimit)
            {
                throw new BusinessRuleException(
                    "credit_terms.invalid_limit", $"The credit limit must be more than 0 and at most {MaxCreditLimit:0} taka.");
            }

            if (paymentDays < 1 || paymentDays > MaxPaymentDays)
            {
                throw new BusinessRuleException(
                    "credit_terms.invalid_payment_days", $"Payment days must be from 1 to {MaxPaymentDays}.");
            }

            CreditLimit = creditLimit;
            PaymentDays = paymentDays;
        }
        else
        {
            // A prepaid buyer has no credit: keeping an old limit would only confuse.
            CreditLimit = 0;
            PaymentDays = 0;
        }

        Terms = terms;
        UpdatedByUserId = userId;
        UpdatedAt = now;
    }
}
