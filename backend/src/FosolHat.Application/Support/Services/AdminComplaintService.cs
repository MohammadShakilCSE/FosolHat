using FosolHat.Application.Common;
using FosolHat.Application.Support.Dtos;
using FosolHat.Application.Support.Interfaces;
using FosolHat.Domain.Support;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Support.Services;

public class AdminComplaintService : IAdminComplaintService
{
    private readonly IComplaintRepository _complaintRepository;
    private readonly ISupportUnitOfWork _unitOfWork;
    private readonly ComplaintPhotoReader _photoReader;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AdminComplaintService> _logger;

    public AdminComplaintService(
        IComplaintRepository complaintRepository,
        ISupportUnitOfWork unitOfWork,
        ComplaintPhotoReader photoReader,
        IOrganizationLookup organizationLookup,
        ICurrentUser currentUser,
        TimeProvider timeProvider,
        ILogger<AdminComplaintService> logger)
    {
        _complaintRepository = complaintRepository;
        _unitOfWork = unitOfWork;
        _photoReader = photoReader;
        _organizationLookup = organizationLookup;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<List<ComplaintDto>> GetAllAsync(ComplaintStatus? status, CancellationToken cancellationToken)
    {
        var complaints = await _complaintRepository.ListAsync(status, cancellationToken);
        var organizations = await _organizationLookup.ListByIdsAsync(
            complaints.Select(c => c.OrganizationId).Distinct().ToList(), cancellationToken);

        var result = new List<ComplaintDto>();
        foreach (var complaint in complaints)
        {
            var organization = organizations.Find(o => o.Id == complaint.OrganizationId);
            result.Add(ComplaintDto.From(complaint, organization?.Name));
        }

        return result;
    }

    public async Task<ComplaintDto> CreditAsync(Guid complaintId, CreditComplaintRequest request, CancellationToken cancellationToken)
    {
        var complaint = await LoadAsync(complaintId, cancellationToken);

        complaint.Credit(request.Amount, request.Note, _currentUser.UserId!.Value, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Complaint {ComplaintId} credited {Amount}", complaint.Id, request.Amount);
        return await ToDtoAsync(complaint, cancellationToken);
    }

    public async Task<ComplaintDto> RejectAsync(Guid complaintId, RejectComplaintRequest request, CancellationToken cancellationToken)
    {
        var complaint = await LoadAsync(complaintId, cancellationToken);

        complaint.Reject(request.Note, _currentUser.UserId!.Value, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Complaint {ComplaintId} rejected", complaint.Id);
        return await ToDtoAsync(complaint, cancellationToken);
    }

    public async Task<ComplaintPhoto> GetPhotoAsync(Guid complaintId, CancellationToken cancellationToken)
    {
        var complaint = await LoadAsync(complaintId, cancellationToken);
        return await _photoReader.LoadAsync(complaint, cancellationToken);
    }

    private async Task<Complaint> LoadAsync(Guid complaintId, CancellationToken cancellationToken)
    {
        var complaint = await _complaintRepository.GetByIdAsync(complaintId, cancellationToken);
        if (complaint == null)
        {
            throw new NotFoundException("complaint.not_found", "There is no complaint with this id.");
        }

        return complaint;
    }

    private async Task<ComplaintDto> ToDtoAsync(Complaint complaint, CancellationToken cancellationToken)
    {
        var organizations = await _organizationLookup.ListByIdsAsync([complaint.OrganizationId], cancellationToken);
        return ComplaintDto.From(complaint, organizations.FirstOrDefault()?.Name);
    }
}
