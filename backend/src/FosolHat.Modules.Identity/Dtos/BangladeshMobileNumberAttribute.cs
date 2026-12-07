using System.ComponentModel.DataAnnotations;
using FosolHat.Modules.Identity.Entities;

namespace FosolHat.Modules.Identity.Dtos;

/// <summary>
/// Rejects text that is not a Bangladeshi mobile number (400 with a field error),
/// using the same rules as <see cref="PhoneNumber.Normalize"/>.
/// </summary>
public sealed class BangladeshMobileNumberAttribute : ValidationAttribute
{
    public BangladeshMobileNumberAttribute()
        : base("Enter a Bangladeshi mobile number, e.g. 01712345678.")
    {
    }

    public override bool IsValid(object? value)
    {
        // Empty values are [Required]'s job.
        if (value == null)
        {
            return true;
        }

        return PhoneNumber.Normalize(value as string) != null;
    }
}
