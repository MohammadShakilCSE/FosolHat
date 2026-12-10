using FosolHat.Domain.Common;
using FosolHat.Domain.Notifications;
using Xunit;

namespace FosolHat.Domain.Tests.Notifications;

public class NotificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static Notification NewNotification()
    {
        return new Notification(NotificationTemplate.DeliveryCompleted, "+8801712345678", "ফসল হাট: পৌঁছেছে।", "delivery-completed:1", Now);
    }

    [Fact]
    public void A_new_message_is_pending_and_due_now()
    {
        var notification = NewNotification();

        Assert.Equal(NotificationStatus.Pending, notification.Status);
        Assert.Equal(Now, notification.NextAttemptAt);
        Assert.Equal(0, notification.Attempts);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_message_needs_a_text(string text)
    {
        var exception = Assert.Throws<BusinessRuleException>(
            () => new Notification(NotificationTemplate.DeliveryCompleted, "+8801712345678", text, "key", Now));

        Assert.Equal("notification.invalid_text", exception.Code);
    }

    [Fact]
    public void A_message_can_not_be_too_long()
    {
        var text = new string('a', Notification.MaxTextLength + 1);

        var exception = Assert.Throws<BusinessRuleException>(
            () => new Notification(NotificationTemplate.DeliveryCompleted, "+8801712345678", text, "key", Now));

        Assert.Equal("notification.invalid_text", exception.Code);
    }

    [Fact]
    public void A_message_needs_a_phone_number()
    {
        var exception = Assert.Throws<BusinessRuleException>(
            () => new Notification(NotificationTemplate.DeliveryCompleted, " ", "text", "key", Now));

        Assert.Equal("notification.recipient_required", exception.Code);
    }

    [Fact]
    public void Marking_sent_records_the_time()
    {
        var notification = NewNotification();

        notification.MarkSent(Now.AddSeconds(5));

        Assert.Equal(NotificationStatus.Sent, notification.Status);
        Assert.Equal(Now.AddSeconds(5), notification.SentAt);
    }

    [Fact]
    public void A_failure_is_retried_later_with_a_growing_delay()
    {
        var notification = NewNotification();

        notification.MarkFailed("gateway timeout", Now);
        Assert.Equal(NotificationStatus.Pending, notification.Status);
        Assert.Equal(Now.AddMinutes(1), notification.NextAttemptAt);

        notification.MarkFailed("gateway timeout", Now);
        Assert.Equal(Now.AddMinutes(5), notification.NextAttemptAt);
        Assert.Equal(2, notification.Attempts);
        Assert.Equal("gateway timeout", notification.LastError);
    }

    [Fact]
    public void After_five_failures_the_message_fails()
    {
        var notification = NewNotification();

        for (var i = 0; i < Notification.MaxAttempts; i++)
        {
            notification.MarkFailed("down", Now);
        }

        Assert.Equal(NotificationStatus.Failed, notification.Status);
    }

    [Fact]
    public void A_failed_message_can_be_sent_again()
    {
        var notification = NewNotification();
        for (var i = 0; i < Notification.MaxAttempts; i++)
        {
            notification.MarkFailed("down", Now);
        }

        notification.Retry(Now.AddHours(3));

        Assert.Equal(NotificationStatus.Pending, notification.Status);
        Assert.Equal(0, notification.Attempts);
        Assert.Equal(Now.AddHours(3), notification.NextAttemptAt);
    }

    [Fact]
    public void Only_a_failed_message_can_be_sent_again()
    {
        var notification = NewNotification();

        var exception = Assert.Throws<BusinessRuleException>(() => notification.Retry(Now));

        Assert.Equal("notification.not_failed", exception.Code);
    }
}
