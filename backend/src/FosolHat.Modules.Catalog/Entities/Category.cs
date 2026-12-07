using FosolHat.SharedKernel;

namespace FosolHat.Modules.Catalog.Entities;

public class Category : Entity
{
    // Needed by EF Core to load categories from the database.
    private Category()
    {
        NameBn = string.Empty;
        NameEn = string.Empty;
    }

    public Category(string nameBn, string nameEn, int sortOrder)
    {
        NameBn = nameBn.Trim();
        NameEn = nameEn.Trim();
        SortOrder = sortOrder;
    }

    public string NameBn { get; private set; }
    public string NameEn { get; private set; }
    public int SortOrder { get; private set; }

    public void Update(string nameBn, string nameEn, int sortOrder)
    {
        NameBn = nameBn.Trim();
        NameEn = nameEn.Trim();
        SortOrder = sortOrder;
    }
}
