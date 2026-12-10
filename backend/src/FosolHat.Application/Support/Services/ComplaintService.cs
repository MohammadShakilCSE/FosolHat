using FosolHat.Application.Common;
using FosolHat.Application.Support.Dtos;
using FosolHat.Application.Support.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Support;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Support.Services;

public class ComplaintService : IComplaintService
{
    // Deliveries shown on the complaints page: a bit longer than the 24-hour window, so the buyer still sees
    // yesterday's delivery (marked as too late) and isn't left wondering where it went.
    private static readonly TimeSpan RecentDeliveries = TimeSpan.FromDays(3);

    private readonly IComplaintRepository _complaintRepository;
    private readonly ISupportUnitOfWork _unitOfWork;
    private readonly IComplaintPhotoStorage _photoStorage;
    private readonly ComplaintPhotoReader _photoReader;
    private readonly IDeliveryLookup _deliveryLookup;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ComplaintService> _logger;

    public ComplaintService(
        IComplaintRepository complaintRepository,
        ISupportUnitOfWork unitOfWork,
        IComplaintPhotoStorage photoStorage,
        ComplaintPhotoReader photoReader,
        IDeliveryLookup deliveryLookup,
        IOrganizationLookup organizationLookup,
        ICurrentUser currentUser,
        TimeProvider timeProvider,
        ILogger<ComplaintService> logger)
    {
        _complaintRepository = complaintRepository;
        _unitOfWork = unitOfWork;
        _photoStorage = photoStorage;
        _photoReader = photoReader;
        _deliveryLookup = deliveryLookup;
        _organizationLookup = organizationLookup;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<List<ComplaintDeliveryDto>> GetDeliveriesAsync(CancellationToken cancellationToken)
    {
        var organization = await GetMyOrganizationAsync(cancellationToken);
        var now = _timeProvider.GetUtcNow();

        var deliveries = await _deliveryLookup.ListDeliveredForOrganizationAsync(
            organization.Id, now - RecentDeliveries, cancellationToken);
        var complaints = await _complaintRepository.ListForDeliveriesAsync(
            deliveries.Select(d => d.DeliveryId).ToList(), cancellationToken);

        var result = new List<ComplaintDeliveryDto>();
        foreach (var delivery in deliveries)
        {
            var lines = new List<ComplaintDeliveryLineDto>();
            foreach (var line in delivery.Lines)
            {
                var alreadyReported = complaints.Any(c => c.DeliveryId == delivery.DeliveryId && c.ProductId == line.ProductId);
                lines.Add(new ComplaintDeliveryLineDto(
                    line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, line.AcceptedQuantity, line.UnitPrice, alreadyReported));
            }

            var deadline = delivery.DeliveredAt + Complaint.Window;
            result.Add(new ComplaintDeliveryDto(delivery.DeliveryId, delivery.DeliveredAt, deadline, now <= deadline, lines));
        }

        return result;
    }

    public async Task<List<ComplaintDto>> GetMineAsync(CancellationToken cancellationToken)
    {
        var organization = await GetMyOrganizationAsync(cancellationToken);
        var complaints = await _complaintRepository.ListForOrganizationAsync(organization.Id, cancellationToken);
        return complaints.Select(c => ComplaintDto.From(c, organization.Name)).ToList();
    }

    public async Task<ComplaintDto> CreateAsync(CreateComplaintRequest request, Stream? photo, CancellationToken cancellationToken)
    {
        var organization = await GetMyOrganizationAsync(cancellationToken);

        var delivery = await _deliveryLookup.GetDeliveredAsync(request.DeliveryId, cancellationToken);
        if (delivery == null)
        {
            throw new NotFoundException("delivery.not_found", "There is no delivered order with this id.");
        }
        if (delivery.OrganizationId != organization.Id)
        {
            throw new ForbiddenException("delivery.not_yours", "This delivery belongs to another buyer.");
        }

        var line = delivery.Lines.Find(l => l.ProductId == request.ProductId);
        if (line == null)
        {
            throw new NotFoundException("delivery_line.not_found", "This product is not in the delivery.");
        }

        if (await _complaintRepository.ExistsAsync(request.DeliveryId, request.ProductId, cancellationToken))
        {
            throw new BusinessRuleException("complaint.already_reported", "You already reported a problem with this product.");
        }

        // Check the photo before anything is created, so a bad file never leaves half a complaint behind.
        (byte[] Content, string Extension)? upload = null;
        if (photo != null)
        {
            upload = await _photoReader.ReadUploadAsync(photo, cancellationToken);
        }

        var product = new ComplaintProduct(
            delivery.DeliveryId, delivery.OrderId, delivery.OrganizationId, delivery.DeliveredAt,
            line.ProductId, line.ProductNameBn, line.ProductNameEn, line.Unit, line.AcceptedQuantity, line.UnitPrice);
        var complaint = new Complaint(
            product, request.Reason, request.Quantity, request.Description, _currentUser.UserId!.Value, _timeProvider.GetUtcNow());

        if (upload != null)
        {
            var fileName = await _photoStorage.SaveAsync(complaint.Id, upload.Value.Content, upload.Value.Extension, cancellationToken);
            complaint.SetPhoto(fileName);
        }

        _complaintRepository.Add(complaint);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Complaint {ComplaintId} reported for delivery {DeliveryId}", complaint.Id, delivery.DeliveryId);
        return ComplaintDto.From(complaint, organization.Name);
    }

    public async Task<ComplaintPhoto> GetPhotoAsync(Guid complaintId, CancellationToken cancellationToken)
    {
        var organization = await GetMyOrganizationAsync(cancellationToken);

        var complaint = await _complaintRepository.GetByIdAsync(complaintId, cancellationToken);
        if (complaint == null)
        {
            throw new NotFoundException("complaint.not_found", "There is no complaint with this id.");
        }
        if (complaint.OrganizationId != organization.Id)
        {
            throw new ForbiddenException("complaint.not_yours", "This complaint belongs to another buyer.");
        }

        return await _photoReader.LoadAsync(complaint, cancellationToken);
    }

    private async Task<OrganizationInfo> GetMyOrganizationAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        var organization = await _organizationLookup.GetForUserAsync(_currentUser.UserId.Value, cancellationToken);
        if (organization == null)
        {
            throw new NotFoundException("complaint.no_organization", "Set up your business or household first.");
        }

        return organization;
    }
}
