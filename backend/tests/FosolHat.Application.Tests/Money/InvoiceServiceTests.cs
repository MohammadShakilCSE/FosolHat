using FosolHat.Application.Common;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Money.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Money;

public class InvoiceServiceTests
{
    private readonly IInvoiceRepository _invoiceRepository = Substitute.For<IInvoiceRepository>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly InvoiceService _service;

    private readonly Guid _buyerId = Guid.NewGuid();
    private readonly OrganizationInfo _organization =
        new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5, Road 2", "Dhanmondi", DeliverySlot.Morning);

    public InvoiceServiceTests()
    {
        _currentUser.UserId.Returns(_buyerId);
        _organizationLookup.GetForUserAsync(_buyerId, Arg.Any<CancellationToken>()).Returns(_organization);
        _service = new InvoiceService(_invoiceRepository, _organizationLookup, _currentUser, _timeProvider);
    }

    private Invoice NewInvoice(Guid organizationId)
    {
        var line = new InvoiceLine(Guid.NewGuid(), new DateOnly(2026, 11, 25), JournalType.DeliveryCharge, "Delivery on 25 Nov 2026", -930);
        var invoice = new Invoice(organizationId, new DateOnly(2026, 11, 23), 0, [line], 7, _timeProvider.Now);
        _invoiceRepository.GetByIdAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);
        return invoice;
    }

    [Fact]
    public async Task GetMyInvoice_returns_the_invoice_with_the_buyers_address()
    {
        var invoice = NewInvoice(_organization.Id);

        var result = await _service.GetMyInvoiceAsync(invoice.Id, CancellationToken.None);

        Assert.Equal(invoice.Number, result.Invoice.Number);
        Assert.Single(result.Invoice.Lines);
        Assert.Equal("Spice Garden", result.OrganizationName);
        Assert.Equal("House 5, Road 2", result.DeliveryAddress);
    }

    [Fact]
    public async Task GetMyInvoice_of_another_buyer_is_not_found()
    {
        var invoice = NewInvoice(Guid.NewGuid());

        var error = await Assert.ThrowsAsync<NotFoundException>(() => _service.GetMyInvoiceAsync(invoice.Id, CancellationToken.None));

        Assert.Equal("invoice.not_found", error.Code);
    }
}
