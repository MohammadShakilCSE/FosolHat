using FosolHat.Application.Common;
using FosolHat.Application.Support.Interfaces;
using FosolHat.Application.Support.Services;
using FosolHat.Domain.Support;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Support;

public class ComplaintReportServiceTests
{
    private readonly IComplaintRepository _complaintRepository = Substitute.For<IComplaintRepository>();
    private readonly IDeliveryLookup _deliveryLookup = Substitute.For<IDeliveryLookup>();
    private readonly IHarvestSourceLookup _harvestSourceLookup = Substitute.For<IHarvestSourceLookup>();
    private readonly IHubLookup _hubLookup = Substitute.For<IHubLookup>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly ComplaintReportService _service;

    private readonly Guid _cycleId = Guid.NewGuid();
    private readonly HubInfo _savar = new(Guid.NewGuid(), "Savar hub", IsActive: true);
    private readonly Guid _tomatoId = Guid.NewGuid();
    private readonly Guid _potatoId = Guid.NewGuid();
    private readonly Guid _rahimId = Guid.NewGuid();
    private readonly Guid _karimId = Guid.NewGuid();
    private readonly List<DeliveryPlaceInfo> _places = [];

    public ComplaintReportServiceTests()
    {
        _hubLookup.ListAsync(Arg.Any<CancellationToken>()).Returns([_savar]);
        _deliveryLookup.ListPlacesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(_places);
        // Tomatoes came only from Rahim; potatoes from Rahim and Karim.
        _harvestSourceLookup.ListSourcesAsync(_cycleId, _savar.Id, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([Source(_tomatoId, _rahimId, "Rahim"), Source(_potatoId, _rahimId, "Rahim"), Source(_potatoId, _karimId, "Karim")]);
        _service = new ComplaintReportService(_complaintRepository, _deliveryLookup, _harvestSourceLookup, _hubLookup, _timeProvider);
    }

    private HarvestSourceInfo Source(Guid productId, Guid farmerId, string name)
    {
        return new HarvestSourceInfo(productId, Guid.NewGuid(), farmerId, name, "+8801811111111", "Kalampur", 10, 5, _timeProvider.Now, null);
    }

    // A complaint about a delivery packed at Savar (or at no hub when hubId is null).
    private Complaint ComplaintAbout(Guid productId, string nameEn, Guid? hubId, ComplaintReason reason = ComplaintReason.BadQuality)
    {
        var deliveryId = Guid.NewGuid();
        _places.Add(new DeliveryPlaceInfo(deliveryId, _cycleId, hubId));
        var product = new ComplaintProduct(
            deliveryId, Guid.NewGuid(), Guid.NewGuid(), _timeProvider.Now.AddHours(-2), productId, "পণ্য", nameEn, "Kg", 10, 60);
        return new Complaint(product, reason, 2, null, Guid.NewGuid(), _timeProvider.Now.AddHours(-1));
    }

    [Fact]
    public async Task Complaints_are_grouped_per_product_hub_and_farmer_without_the_rejected_ones()
    {
        var tomato1 = ComplaintAbout(_tomatoId, "Tomato", _savar.Id);
        var tomato2 = ComplaintAbout(_tomatoId, "Tomato", _savar.Id, ComplaintReason.Damaged);
        tomato2.Credit(60, null, Guid.NewGuid(), _timeProvider.Now);
        var potato = ComplaintAbout(_potatoId, "Potato", _savar.Id);
        var rejected = ComplaintAbout(_tomatoId, "Tomato", _savar.Id);
        rejected.Reject("Looked fine on the photo", Guid.NewGuid(), _timeProvider.Now);
        var noHub = ComplaintAbout(_potatoId, "Potato", hubId: null);
        _complaintRepository.ListCreatedBetweenAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([tomato1, tomato2, potato, rejected, noHub]);

        var report = await _service.GetAsync(null, null, CancellationToken.None);

        Assert.Equal(5, report.Summary.Total);
        Assert.Equal(1, report.Summary.Rejected);
        Assert.Equal(1, report.Summary.Credited);
        Assert.Equal(60, report.Summary.CreditedAmount);
        Assert.Equal(600, report.Summary.ClaimedAmount);
        Assert.Equal(1, report.Summary.WithoutKnownFarmer);

        // Two counted complaints each (the rejected tomato isn't counted); a tie is sorted by name.
        Assert.Equal(["Potato", "Tomato"], report.Products.Select(p => p.ProductNameEn));
        var tomato = report.Products[1];
        Assert.Equal(2, tomato.Complaints);
        Assert.Equal(1, tomato.Damaged);
        Assert.Equal(4, tomato.Quantity);

        Assert.Equal(["Savar hub", "No hub"], report.Hubs.Select(h => h.HubName));
        Assert.Equal(3, report.Hubs[0].Complaints);

        var rahim = report.Farmers[0];
        Assert.Equal("Rahim", rahim.FarmerName);
        Assert.Equal(3, rahim.Complaints);
        Assert.Equal(2, rahim.OnlySource);
        Assert.Equal(["Potato", "Tomato"], rahim.Products);
        var karim = report.Farmers[1];
        Assert.Equal(1, karim.Complaints);
        Assert.Equal(0, karim.OnlySource);
    }

    [Fact]
    public async Task Without_dates_the_last_30_days_in_Bangladesh_time_are_used()
    {
        _complaintRepository.ListCreatedBetweenAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var report = await _service.GetAsync(null, null, CancellationToken.None);

        Assert.Equal(29, report.To.DayNumber - report.From.DayNumber);
        // Bangladesh is UTC+6: the first day starts at 18:00 UTC the evening before.
        await _complaintRepository.Received(1).ListCreatedBetweenAsync(
            new DateTimeOffset(report.From.AddDays(-1).ToDateTime(new TimeOnly(18, 0)), TimeSpan.Zero),
            new DateTimeOffset(report.To.ToDateTime(new TimeOnly(18, 0)), TimeSpan.Zero),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("2026-12-10", "2026-12-01")]
    [InlineData("2025-01-01", "2026-12-01")]
    public async Task A_reversed_or_too_long_period_is_refused(string from, string to)
    {
        var exception = await Assert.ThrowsAsync<BadRequestException>(
            () => _service.GetAsync(DateOnly.Parse(from), DateOnly.Parse(to), CancellationToken.None));

        Assert.Equal("report.invalid_period", exception.Code);
    }
}
