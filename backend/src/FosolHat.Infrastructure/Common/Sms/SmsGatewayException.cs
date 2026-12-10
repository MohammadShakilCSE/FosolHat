namespace FosolHat.Infrastructure.Common.Sms;

/// <summary>The SMS gateway refused a message or answered with something we don't understand.</summary>
public class SmsGatewayException : Exception
{
    public SmsGatewayException(string message) : base(message)
    {
    }
}
