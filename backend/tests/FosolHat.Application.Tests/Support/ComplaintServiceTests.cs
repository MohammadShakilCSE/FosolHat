using FosolHat.Application.Common;
using FosolHat.Application.Support.Dtos;
using FosolHat.Application.Support.Interfaces;
using FosolHat.Application.Support.Services;
using FosolHat.Domain.Common;
using FosolHat.Domain.Support;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace FosolHat.Application.Tests.Support;

public class ComplaintServiceTests
{
    private readonly IComplaintRepository _complaintRepository = Substitute.For<IComplaintRepository>();
    private readonly ISupportUnitOfWork _unitOfWork = Substitute.For<ISupportUnitOfWork>();
    private readonly IComplaintPhotoStorage _photoStorage = Substitute.For<IComplaintPhotoStorage>();
    private readonly IDeliveryLookup _deliveryLookup = Substitute.For<IDeliveryLookup>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly ComplaintService _service;

    private readonly Guid _userId = Guid.NewGuid();
    private readonly OrganizationInfo _spiceGarden = new(Guid.NewGuid(), "Spice Garden", Market.Dhaka, "+8801711111111", "House 5", "Dhanmondi", DeliverySlot.Morning);
    private readonly Guid _tomatoId = Guid.NewGuid();

    public ComplaintServiceTests()
    {
        _service = new ComplaintService(
            _complaintRepository, _unitOfWork, _photoStorage, new ComplaintPhotoReader(_photoStorage, new FakeImageSanitizer()), _deliveryLookup,
            _organizationLookup, _currentUser, _timeProvider, NullLogger<ComplaintService>.Instance);
        _currentUser.UserId.Returns(_userId);
        _organizationLookup.GetForUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(_spiceGarden);
        _complaintRepository.ListForDeliveriesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
    }

    private DeliveredOrderDetailsInfo Delivery(Guid organizationId, DateTimeOffset deliveredAt)
    {
        return new DeliveredOrderDetailsInfo(
            Guid.NewGuid(), Guid.NewGuid(), organizationId, deliveredAt,
            [new DeliveredLineInfo(_tomatoId, "টমেটো", "Tomato", "Kg", 5, 60)]);
    }

    private DeliveredOrderDetailsInfo GivenDelivered(Guid organizationId)
    {
        var delivery = Delivery(organizationId, _timeProvider.Now.AddHours(-2));
        _deliveryLookup.GetDeliveredAsync(delivery.DeliveryId, Arg.Any<CancellationToken>()).Returns(delivery);
        return delivery;
    }

    [Fact]
    public async Task Reports_a_problem_with_a_photo()
    {
        var delivery = GivenDelivered(_spiceGarden.Id);
        _photoStorage.SaveAsync(Arg.Any<Guid>(), Arg.Any<byte[]>(), ".png", Arg.Any<CancellationToken>()).Returns("abc.png");
        var png = new MemoryStream([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00]);

        var result = await _service.CreateAsync(
            new CreateComplaintRequest(delivery.DeliveryId, _tomatoId, ComplaintReason.BadQuality, 2, null), png, CancellationToken.None);

        Assert.Equal(120, result.ClaimedAmount);
        Assert.True(result.HasPhoto);
        _complaintRepository.Received(1).Add(Arg.Is<Complaint>(c => c.OrganizationId == _spiceGarden.Id && c.PhotoFileName == "abc.png"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_photo_that_is_not_an_image_is_refused_before_anything_is_saved()
    {
        var delivery = GivenDelivered(_spiceGarden.Id);

        var exception = await Assert.ThrowsAsync<BadRequestException>(() => _service.CreateAsync(
            new CreateComplaintRequest(delivery.DeliveryId, _tomatoId, ComplaintReason.BadQuality, 2, null),
            new MemoryStream("not an image"u8.ToArray()), CancellationToken.None));

        Assert.Equal("complaint.photo_invalid", exception.Code);
        _complaintRepository.DidNotReceive().Add(Arg.Any<Complaint>());
    }

    [Fact]
    public async Task Another_buyers_delivery_is_forbidden()
    {
        var delivery = GivenDelivered(Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.CreateAsync(
            new CreateComplaintRequest(delivery.DeliveryId, _tomatoId, ComplaintReason.BadQuality, 1, null), null, CancellationToken.None));

        Assert.Equal("delivery.not_yours", exception.Code);
    }

    [Fact]
    public async Task A_product_already_reported_is_refused()
    {
        var delivery = GivenDelivered(_spiceGarden.Id);
        _complaintRepository.ExistsAsync(delivery.DeliveryId, _tomatoId, Arg.Any<CancellationToken>()).Returns(true);

        var exception = await Assert.ThrowsAsync<BusinessRuleException>(() => _service.CreateAsync(
            new CreateComplaintRequest(delivery.DeliveryId, _tomatoId, ComplaintReason.BadQuality, 1, null), null, CancellationToken.None));

        Assert.Equal("complaint.already_reported", exception.Code);
    }

    [Fact]
    public async Task An_undelivered_delivery_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.CreateAsync(
            new CreateComplaintRequest(Guid.NewGuid(), _tomatoId, ComplaintReason.BadQuality, 1, null), null, CancellationToken.None));

        Assert.Equal("delivery.not_found", exception.Code);
    }

    [Fact]
    public async Task Without_an_organization_there_is_nothing_to_complain_about()
    {
        _organizationLookup.GetForUserAsync(_userId, Arg.Any<CancellationToken>()).Returns((OrganizationInfo?)null);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.GetDeliveriesAsync(CancellationToken.None));

        Assert.Equal("complaint.no_organization", exception.Code);
    }

    [Fact]
    public async Task Recent_deliveries_show_the_deadline_and_what_was_already_reported()
    {
        var today = Delivery(_spiceGarden.Id, _timeProvider.Now.AddHours(-2));
        var twoDaysAgo = Delivery(_spiceGarden.Id, _timeProvider.Now.AddDays(-2));
        _deliveryLookup.ListDeliveredForOrganizationAsync(_spiceGarden.Id, _timeProvider.Now.AddDays(-3), Arg.Any<CancellationToken>())
            .Returns([today, twoDaysAgo]);
        var reported = new Complaint(
            new ComplaintProduct(today.DeliveryId, today.OrderId, _spiceGarden.Id, today.DeliveredAt, _tomatoId, "টমেটো", "Tomato", "Kg", 5, 60),
            ComplaintReason.Damaged, 1, null, _userId, _timeProvider.Now);
        _complaintRepository.ListForDeliveriesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([reported]);

        var result = await _service.GetDeliveriesAsync(CancellationToken.None);

        Assert.True(result[0].CanComplain);
        Assert.True(result[0].Lines[0].AlreadyReported);
        Assert.False(result[1].CanComplain);
        Assert.False(result[1].Lines[0].AlreadyReported);
    }

    [Fact]
    public async Task Another_buyers_photo_is_forbidden()
    {
        var other = new Complaint(
            new ComplaintProduct(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _timeProvider.Now, _tomatoId, "টমেটো", "Tomato", "Kg", 5, 60),
            ComplaintReason.Damaged, 1, null, Guid.NewGuid(), _timeProvider.Now);
        _complaintRepository.GetByIdAsync(other.Id, Arg.Any<CancellationToken>()).Returns(other);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => _service.GetPhotoAsync(other.Id, CancellationToken.None));

        Assert.Equal("complaint.not_yours", exception.Code);
    }
}
