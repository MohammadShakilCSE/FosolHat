using FosolHat.Domain.Common;
using FosolHat.Domain.Identity;
using Xunit;

namespace FosolHat.Domain.Tests.Identity;

public class UserPasswordTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(15);

    private static User UserWithPassword(string password)
    {
        var user = new User("+8801712345678", UserRole.Buyer, Now);
        user.SetPassword(password, Now);
        return user;
    }

    [Fact]
    public void The_password_is_stored_only_as_a_salted_hash()
    {
        var first = UserWithPassword("green-mango-42");
        var second = UserWithPassword("green-mango-42");

        Assert.DoesNotContain("green-mango-42", first.PasswordHash);
        Assert.NotEqual(first.PasswordHash, second.PasswordHash);
        Assert.Equal(Now, first.PasswordChangedAt);
    }

    [Fact]
    public void The_right_password_is_correct_and_a_wrong_one_is_counted()
    {
        var user = UserWithPassword("green-mango-42");

        Assert.Equal(PasswordCheckResult.Wrong, user.CheckPassword("Green-mango-42", Now, 5, Lockout));
        Assert.Equal(1, user.FailedPasswordAttempts);
        Assert.Equal(PasswordCheckResult.Correct, user.CheckPassword("green-mango-42", Now, 5, Lockout));
        Assert.Equal(0, user.FailedPasswordAttempts);
    }

    [Fact]
    public void A_user_without_a_password_gets_not_set()
    {
        var user = new User("+8801712345678", UserRole.Buyer, Now);

        Assert.Equal(PasswordCheckResult.NotSet, user.CheckPassword("anything-at-all", Now, 5, Lockout));
    }

    [Fact]
    public void Too_many_wrong_passwords_lock_the_account_until_the_lockout_ends()
    {
        var user = UserWithPassword("green-mango-42");
        for (var i = 0; i < 3; i++)
        {
            user.CheckPassword("wrong-password", Now, 3, Lockout);
        }

        Assert.Equal(PasswordCheckResult.LockedOut, user.CheckPassword("green-mango-42", Now.AddMinutes(14), 3, Lockout));
        Assert.Equal(PasswordCheckResult.Correct, user.CheckPassword("green-mango-42", Now.AddMinutes(15), 3, Lockout));
    }

    [Fact]
    public void Setting_a_new_password_lifts_the_lock()
    {
        var user = UserWithPassword("green-mango-42");
        for (var i = 0; i < 3; i++)
        {
            user.CheckPassword("wrong-password", Now, 3, Lockout);
        }

        user.SetPassword("ripe-jackfruit-7", Now);

        Assert.Null(user.LockedUntil);
        Assert.Equal(PasswordCheckResult.Correct, user.CheckPassword("ripe-jackfruit-7", Now, 3, Lockout));
    }

    [Theory]
    [InlineData("short")]
    [InlineData("")]
    public void A_password_shorter_than_8_characters_is_refused(string password)
    {
        var user = new User("+8801712345678", UserRole.Buyer, Now);

        var exception = Assert.Throws<BusinessRuleException>(() => user.SetPassword(password, Now));

        Assert.Equal("password.invalid_length", exception.Code);
    }
}
