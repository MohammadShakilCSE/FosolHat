using FosolHat.Domain.Common;

namespace FosolHat.Domain.Ordering;

/// <summary>
/// A box of seasonal produce that households subscribe to (e.g. "Small family box"). Ops choose its contents every week
/// (<see cref="FarmBoxWeek"/>); each subscriber gets a draft order with those contents at that week's prices.
/// </summary>
public class FarmBox : Entity
{
    /// <summary>Largest "about" price of a box (BDT).</summary>
    public const decimal MaxApproxPrice = 100_000m;

    // Needed by EF Core to load boxes from the database.
    private FarmBox()
    {
        NameEn = "";
        NameBn = "";
    }

    /// <param name="nameEn">Name in English, e.g. "Small family box".</param>
    /// <param name="nameBn">Name in Bangla.</param>
    /// <param name="descriptionEn">Who it is for, in English (optional).</param>
    /// <param name="descriptionBn">Who it is for, in Bangla (optional).</param>
    /// <param name="approxPrice">What a box usually costs a week (BDT), shown to buyers. Each week's contents aim for it.</param>
    /// <param name="now">The current time (UTC).</param>
    public FarmBox(string nameEn, string nameBn, string? descriptionEn, string? descriptionBn, decimal approxPrice, DateTimeOffset now)
    {
        NameEn = nameEn;
        NameBn = nameBn;
        IsActive = true;
        CreatedAt = now;
        ChangeDetails(nameEn, nameBn, descriptionEn, descriptionBn, approxPrice, now);
    }

    public string NameEn { get; private set; }
    public string NameBn { get; private set; }

    /// <summary>Who the box is for, in English, or null.</summary>
    public string? DescriptionEn { get; private set; }

    /// <summary>Who the box is for, in Bangla, or null.</summary>
    public string? DescriptionBn { get; private set; }

    /// <summary>What a box usually costs a week (BDT). The real price is the sum of the week's contents at that week's prices.</summary>
    public decimal ApproxPrice { get; private set; }

    /// <summary>False when the box is no longer offered: nobody can subscribe, and no orders are created from it.</summary>
    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Changes the names, descriptions and price. Throws <c>farm_box.invalid_price</c>.</summary>
    public void ChangeDetails(string nameEn, string nameBn, string? descriptionEn, string? descriptionBn, decimal approxPrice, DateTimeOffset now)
    {
        if (approxPrice <= 0 || approxPrice > MaxApproxPrice || decimal.Round(approxPrice, 2) != approxPrice)
        {
            throw new BusinessRuleException(
                "farm_box.invalid_price", $"The price must be more than 0 and at most {MaxApproxPrice}, with at most 2 decimal places.");
        }

        NameEn = nameEn;
        NameBn = nameBn;
        DescriptionEn = descriptionEn;
        DescriptionBn = descriptionBn;
        ApproxPrice = approxPrice;
        UpdatedAt = now;
    }

    public void Deactivate(DateTimeOffset now)
    {
        IsActive = false;
        UpdatedAt = now;
    }

    public void Activate(DateTimeOffset now)
    {
        IsActive = true;
        UpdatedAt = now;
    }
}
