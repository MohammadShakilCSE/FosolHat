using FosolHat.Domain.Common;

namespace FosolHat.Domain.Notifications;

/// <summary>
/// One SMS in the outbox. Messages are queued first and sent by a background job, so a slow or broken SMS gateway
/// never blocks the work that caused the message. A failed send is retried later, up to <see cref="MaxAttempts"/> times.
/// </summary>
public class Notification : Entity
{
    /// <summary>After this many failed sends the message is marked <see cref="NotificationStatus.Failed"/>.</summary>
    public const int MaxAttempts = 5;

    /// <summary>Longest message text. Bangla SMS are split into parts of 70 characters, so keep messages short.</summary>
    public const int MaxTextLength = 500;

    // Wait longer after each failure: 1 minute, 5 minutes, 15 minutes, 1 hour.
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromHours(1),
    ];

    /// <summary>Queues a message.</summary>
    /// <param name="template">Which message it is.</param>
    /// <param name="recipientPhone">The phone number to send to, e.g. "+8801712345678".</param>
    /// <param name="text">The text to send.</param>
    /// <param name="dedupeKey">Unique per message, e.g. "delivery-completed:{deliveryId}", so the same message is never queued twice.</param>
    /// <param name="now">The current time (UTC).</param>
    public Notification(NotificationTemplate template, string recipientPhone, string text, string dedupeKey, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(recipientPhone))
        {
            throw new BusinessRuleException("notification.recipient_required", "A message needs a phone number to send to.");
        }

        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxTextLength)
        {
            throw new BusinessRuleException(
                "notification.invalid_text", $"A message needs a text of at most {MaxTextLength} characters.");
        }

        Template = template;
        RecipientPhone = recipientPhone;
        Text = text;
        DedupeKey = dedupeKey;
        Status = NotificationStatus.Pending;
        Attempts = 0;
        NextAttemptAt = now;
        CreatedAt = now;
    }

    // For EF Core.
    private Notification()
    {
        RecipientPhone = null!;
        Text = null!;
        DedupeKey = null!;
    }

    public NotificationTemplate Template { get; private set; }

    /// <summary>The phone number it goes to.</summary>
    public string RecipientPhone { get; private set; }

    public string Text { get; private set; }

    /// <summary>Unique per message; stops the same message from being queued twice.</summary>
    public string DedupeKey { get; private set; }

    public NotificationStatus Status { get; private set; }

    /// <summary>How many sends have failed so far.</summary>
    public int Attempts { get; private set; }

    /// <summary>The gateway's error message from the last failed send, or null.</summary>
    public string? LastError { get; private set; }

    /// <summary>When the job may try to send it (again). Only used while <see cref="NotificationStatus.Pending"/>.</summary>
    public DateTimeOffset NextAttemptAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>When the gateway accepted it, or null.</summary>
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>The gateway accepted the message.</summary>
    public void MarkSent(DateTimeOffset now)
    {
        Status = NotificationStatus.Sent;
        SentAt = now;
        LastError = null;
    }

    /// <summary>Sending failed: try again later, or give up after <see cref="MaxAttempts"/> failures.</summary>
    /// <param name="error">What went wrong (shortened to 500 characters).</param>
    /// <param name="now">The current time (UTC).</param>
    public void MarkFailed(string error, DateTimeOffset now)
    {
        Attempts++;
        LastError = error.Length > 500 ? error[..500] : error;

        if (Attempts >= MaxAttempts)
        {
            Status = NotificationStatus.Failed;
            return;
        }

        NextAttemptAt = now + RetryDelays[Attempts - 1];
    }

    /// <summary>Ops send a failed message again, for example after the gateway was fixed: it starts over.</summary>
    public void Retry(DateTimeOffset now)
    {
        if (Status != NotificationStatus.Failed)
        {
            throw new BusinessRuleException("notification.not_failed", "Only a failed message can be sent again.");
        }

        Status = NotificationStatus.Pending;
        Attempts = 0;
        NextAttemptAt = now;
    }
}
