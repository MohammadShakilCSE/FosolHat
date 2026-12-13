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

public class AdminComplaintServiceTests
{
    private readonly IComplaintRepository _complaintRepository = Substitute.For<IComplaintRepository>();
    private readonly ISupportUnitOfWork _unitOfWork = Substitute.For<ISupportUnitOfWork>();
    private readonly IComplaintPhotoStorage _photoStorage = Substitute.For<IComplaintPhotoStorage>();
    private readonly IOrganizationLookup _organizationLookup = Substitute.For<IOrganizationLookup>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FixedTimeProvider _timeProvider = new();
    private readonly AdminComplaintService _service;
    private readonly Complaint _complaint;

    public AdminComplaintServiceTests()
    {
        _service = new AdminComplaintService(
            _complaintRepository, _unitOfWork, new ComplaintPhotoReader(_photoStorage, new FakeImageSanitizer()), _organizationLookup, _currentUser,
            _timeProvider, NullLogger<AdminComplaintService>.Instance);
        _currentUser.UserId.Returns(Guid.NewGuid());
        _organizationLookup.ListByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        _complaint = new Complaint(
            new ComplaintProduct(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _timeProvider.Now.AddHours(-1), Guid.NewGuid(), "টমেটো", "Tomato", "Kg", 5, 60),
            ComplaintReason.BadQuality, 2, null, Guid.NewGuid(), _timeProvider.Now);
        _complaintRepository.GetByIdAsync(_complaint.Id, Arg.Any<CancellationToken>()).Returns(_complaint);
    }

    [Fact]
    public async Task Credit_resolves_and_saves()
    {
        var result = await _service.CreditAsync(_complaint.Id, new CreditComplaintRequest(120, null), CancellationToken.None);

        Assert.Equal(ComplaintStatus.Credited, result.Status);
        Assert.Equal(120, result.CreditAmount);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Crediting_more_than_claimed_is_refused()
    {
        var exception = await Assert.ThrowsAsync<BusinessRuleException>(
            () => _service.CreditAsync(_complaint.Id, new CreditComplaintRequest(500, null), CancellationToken.None));

        Assert.Equal("complaint.invalid_credit", exception.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reject_resolves_with_the_note()
    {
        var result = await _service.RejectAsync(_complaint.Id, new RejectComplaintRequest("Looks fresh in the photo"), CancellationToken.None);

        Assert.Equal(ComplaintStatus.Rejected, result.Status);
        Assert.Equal("Looks fresh in the photo", result.ResolutionNote);
    }

    [Fact]
    public async Task An_unknown_complaint_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => _service.RejectAsync(Guid.NewGuid(), new RejectComplaintRequest("No"), CancellationToken.None));

        Assert.Equal("complaint.not_found", exception.Code);
    }

    [Fact]
    public async Task A_complaint_without_photo_has_no_photo()
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(() => _service.GetPhotoAsync(_complaint.Id, CancellationToken.None));

        Assert.Equal("complaint.no_photo", exception.Code);
    }
}
