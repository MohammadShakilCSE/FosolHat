using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using Xunit;

namespace FosolHat.Domain.Tests.Money;

public class InvoiceTests
{
    // Monday 14 Dec 2026, 02:00 in Dhaka.
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 20, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly LastMonday = new(2026, 12, 7);

    private static InvoiceLine Line(decimal amount, JournalType type = JournalType.DeliveryCharge)
    {
        return new InvoiceLine(Guid.NewGuid(), LastMonday.AddDays(2), type, "Delivery on 9 Dec 2026", amount);
    }

    [Fact]
    public void An_invoice_adds_the_week_to_the_opening_balance()
    {
        var invoice = new Invoice(Guid.NewGuid(), LastMonday, -200, [Line(-930), Line(500, JournalType.TopUp)], 7, Now);

        Assert.Equal(new DateOnly(2026, 12, 13), invoice.PeriodEnd);
        Assert.Equal(-630, invoice.ClosingBalance);
        Assert.Equal(630, invoice.AmountDue);
        Assert.Equal(930, invoice.Charges);
        Assert.Equal(500, invoice.PaymentsAndCredits);
        Assert.Equal(new DateOnly(2026, 12, 21), invoice.DueDate);
        Assert.Equal(InvoiceStatus.Open, invoice.Status);
        Assert.StartsWith("INV-20261207-", invoice.Number);
    }

    [Fact]
    public void Nothing_owed_means_paid_at_once()
    {
        var invoice = new Invoice(Guid.NewGuid(), LastMonday, 1000, [Line(-930)], 7, Now);

        Assert.Equal(0, invoice.AmountDue);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }

    [Fact]
    public void A_week_starts_on_monday()
    {
        var exception = Assert.Throws<BusinessRuleException>(() => new Invoice(Guid.NewGuid(), LastMonday.AddDays(1), 0, [Line(-10)], 7, Now));
        Assert.Equal("invoice.period_not_a_week", exception.Code);
    }

    [Fact]
    public void It_is_paid_when_the_money_paid_in_covers_it()
    {
        var invoice = new Invoice(Guid.NewGuid(), LastMonday, 0, [Line(-930)], 7, Now);

        Assert.False(invoice.MarkPaidIfCovered(900, Now.AddDays(1)));
        Assert.True(invoice.MarkPaidIfCovered(930, Now.AddDays(2)));
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }

    [Fact]
    public void It_is_overdue_only_after_the_due_date()
    {
        var invoice = new Invoice(Guid.NewGuid(), LastMonday, 0, [Line(-930)], 7, Now);

        Assert.False(invoice.IsOverdue(invoice.DueDate));
        Assert.True(invoice.IsOverdue(invoice.DueDate.AddDays(1)));
    }

    [Fact]
    public void Credit_terms_need_a_limit_and_payment_days()
    {
        var terms = new CreditTerms(Guid.NewGuid());

        Assert.Equal("credit_terms.invalid_limit",
            Assert.Throws<BusinessRuleException>(() => terms.Change(PaymentTerms.Credit, 0, 7, Guid.NewGuid(), Now)).Code);
        Assert.Equal("credit_terms.invalid_payment_days",
            Assert.Throws<BusinessRuleException>(() => terms.Change(PaymentTerms.Credit, 5000, 0, Guid.NewGuid(), Now)).Code);

        terms.Change(PaymentTerms.Credit, 5000, 7, Guid.NewGuid(), Now);
        Assert.Equal(5000, terms.CreditLimit);

        terms.Change(PaymentTerms.Prepaid, 5000, 7, Guid.NewGuid(), Now);
        Assert.Equal(0, terms.CreditLimit);
        Assert.Equal(0, terms.PaymentDays);
    }
}
