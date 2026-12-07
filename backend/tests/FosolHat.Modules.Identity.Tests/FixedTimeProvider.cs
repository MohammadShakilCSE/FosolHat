namespace FosolHat.Modules.Identity.Tests;

// A clock the test controls: set Now, or move it forward, to test expiry and waiting rules.
public class FixedTimeProvider : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow()
    {
        return Now;
    }
}
