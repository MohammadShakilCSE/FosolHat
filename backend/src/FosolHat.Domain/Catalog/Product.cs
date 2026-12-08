using FosolHat.Domain.Common;

namespace FosolHat.Domain.Catalog;

/// <summary>
/// Something Fosol Hat can sell (e.g. Tomato, sold per Kg). This is the master record only:
/// the price changes every week and will live in a price list per cycle, not here.
/// </summary>
public class Product : Entity
{
    // Needed by EF Core to load products from the database.
    private Product()
    {
        NameBn = string.Empty;
        NameEn = string.Empty;
    }

    public Product(string nameBn, string nameEn, Guid categoryId, ProductUnit unit)
    {
        NameBn = nameBn.Trim();
        NameEn = nameEn.Trim();
        CategoryId = categoryId;
        Unit = unit;
        IsActive = true;
    }

    public string NameBn { get; private set; }
    public string NameEn { get; private set; }
    public Guid CategoryId { get; private set; }
    public ProductUnit Unit { get; private set; }

    // Products are never deleted, because old orders still point to them. Inactive products are hidden from buyers.
    public bool IsActive { get; private set; }

    /// <summary>File name of the product photo in the image storage, or null when the product has no photo.</summary>
    public string? ImageFileName { get; private set; }

    public void Update(string nameBn, string nameEn, Guid categoryId, ProductUnit unit)
    {
        NameBn = nameBn.Trim();
        NameEn = nameEn.Trim();
        CategoryId = categoryId;
        Unit = unit;
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Activate()
    {
        IsActive = true;
    }

    /// <summary>Points the product to a newly stored photo (replacing any earlier one).</summary>
    public void SetImage(string imageFileName)
    {
        ImageFileName = imageFileName;
    }

    public void RemoveImage()
    {
        ImageFileName = null;
    }
}
