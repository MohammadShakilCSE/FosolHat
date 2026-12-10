namespace FosolHat.Infrastructure.Money.Payments;

/// <summary>A payment provider refused a call or answered with something we don't understand.</summary>
public class PaymentGatewayException : Exception
{
    public PaymentGatewayException(string message) : base(message)
    {
    }
}
