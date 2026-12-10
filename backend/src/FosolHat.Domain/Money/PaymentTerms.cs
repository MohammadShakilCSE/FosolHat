namespace FosolHat.Domain.Money;

/// <summary>How a buyer organization pays.</summary>
public enum PaymentTerms
{
    /// <summary>The default: the buyer pays into the wallet (online, cash, bank). No invoices.</summary>
    Prepaid,

    /// <summary>The buyer may owe up to a credit limit and gets a weekly invoice, due after a number of days.</summary>
    Credit,
}
