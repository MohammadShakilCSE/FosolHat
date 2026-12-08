using FosolHat.Application.Catalog.Dtos;
using FosolHat.Domain.Catalog;
using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Catalog.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Catalog;

public class CategoryServiceTests
{
    private readonly ICategoryRepository _categoryRepository = Substitute.For<ICategoryRepository>();
    private readonly ICatalogUnitOfWork _unitOfWork = Substitute.For<ICatalogUnitOfWork>();
    private readonly CategoryService _categoryService;

    public CategoryServiceTests()
    {
        _categoryService = new CategoryService(_categoryRepository, _unitOfWork);
    }

    [Fact]
    public async Task Create_adds_the_category_and_saves()
    {
        var request = new SaveCategoryRequest("সবজি", "Vegetables", 1);

        var result = await _categoryService.CreateAsync(request, CancellationToken.None);

        Assert.Equal("Vegetables", result.NameEn);
        _categoryRepository.Received(1).Add(Arg.Is<Category>(c => c.NameEn == "Vegetables"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_with_a_name_that_is_taken_is_not_allowed()
    {
        _categoryRepository.NameExistsAsync("Vegetables", null, Arg.Any<CancellationToken>()).Returns(true);
        var request = new SaveCategoryRequest("সবজি", "Vegetables", 1);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _categoryService.CreateAsync(request, CancellationToken.None));

        Assert.Equal("category.name_taken", error.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_of_a_missing_category_returns_not_found()
    {
        var request = new SaveCategoryRequest("সবজি", "Vegetables", 1);

        var error = await Assert.ThrowsAsync<NotFoundException>(
            () => _categoryService.UpdateAsync(Guid.NewGuid(), request, CancellationToken.None));

        Assert.Equal("category.not_found", error.Code);
    }
}
