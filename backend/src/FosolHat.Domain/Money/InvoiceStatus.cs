namespace FosolHat.Domain.Money;

/// <summary>Whether an invoice still has something to pay. "Overdue" is not stored: it is Open after the due date.</summary>
public enum InvoiceStatus
{
    Open,
    Paid,
}
