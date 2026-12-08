using FosolHat.Domain.Catalog;
using Xunit;

namespace FosolHat.Domain.Tests.Catalog;

public class ProductTests
{
    private static Product CreateProduct()
    {
        return new Product(" টমেটো ", " Tomato ", Guid.NewGuid(), ProductUnit.Kg);
    }

    [Fact]
    public void New_product_is_active_and_names_are_trimmed()
    {
        var product = CreateProduct();

        Assert.True(product.IsActive);
        Assert.Equal("টমেটো", product.NameBn);
        Assert.Equal("Tomato", product.NameEn);
    }

    [Fact]
    public void Deactivate_hides_the_product_and_activate_shows_it_again()
    {
        var product = CreateProduct();

        product.Deactivate();
        Assert.False(product.IsActive);

        product.Activate();
        Assert.True(product.IsActive);
    }

    [Fact]
    public void Update_changes_all_editable_fields()
    {
        var product = CreateProduct();
        var newCategoryId = Guid.NewGuid();

        product.Update("ডিম", "Egg", newCategoryId, ProductUnit.Dozen);

        Assert.Equal("ডিম", product.NameBn);
        Assert.Equal("Egg", product.NameEn);
        Assert.Equal(newCategoryId, product.CategoryId);
        Assert.Equal(ProductUnit.Dozen, product.Unit);
    }

    [Fact]
    public void New_product_has_no_photo_and_SetImage_then_RemoveImage_change_it()
    {
        var product = CreateProduct();
        Assert.Null(product.ImageFileName);

        product.SetImage("tomato-1a2b3c4d.jpg");
        Assert.Equal("tomato-1a2b3c4d.jpg", product.ImageFileName);

        product.RemoveImage();
        Assert.Null(product.ImageFileName);
    }
}
