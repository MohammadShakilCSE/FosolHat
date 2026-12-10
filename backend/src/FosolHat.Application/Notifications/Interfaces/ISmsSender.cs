namespace FosolHat.Application.Notifications.Interfaces;

/// <summary>Sends one SMS through the SMS gateway. Implemented in Infrastructure; swap the class to change provider.</summary>
public interface ISmsSender
{
    /// <summary>Sends the text. Throws when the gateway refuses it or can't be reached; the outbox then retries later.</summary>
    /// <param name="phoneNumber">E.g. "+8801712345678".</param>
    /// <param name="text">The message.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task SendAsync(string phoneNumber, string text, CancellationToken cancellationToken);
}
