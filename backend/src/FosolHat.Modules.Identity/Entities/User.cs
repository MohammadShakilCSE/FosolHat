using FosolHat.SharedKernel;

namespace FosolHat.Modules.Identity.Entities;

/// <summary>
/// Someone who can log in. Identified by phone number only (no passwords): they prove it with an SMS code.
/// Created automatically the first time a phone number logs in.
/// </summary>
public class User : Entity
{
    // Needed by EF Core to load users from the database.
    private User()
    {
        PhoneNumber = string.Empty;
    }

    public User(string phoneNumber, UserRole role, DateTimeOffset now)
    {
        PhoneNumber = phoneNumber;
        Role = role;
        IsActive = true;
        CreatedAt = now;
    }

    /// <summary>Always in the format +8801XXXXXXXXX (see <see cref="Entities.PhoneNumber"/>).</summary>
    public string PhoneNumber { get; private set; }
    public UserRole Role { get; private set; }

    /// <summary>Deactivated users cannot log in or refresh their tokens.</summary>
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }

    public void RecordLogin(DateTimeOffset now)
    {
        LastLoginAt = now;
    }

    public void ChangeRole(UserRole role)
    {
        Role = role;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }
}
