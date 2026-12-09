using FosolHat.Application.Common;
using FosolHat.Application.Identity.Dtos;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Identity;

namespace FosolHat.Application.Identity.Services;

public class OrganizationAdminService : IOrganizationAdminService
{
    private readonly IOrganizationRepository _organizationRepository;
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public OrganizationAdminService(
        IOrganizationRepository organizationRepository,
        IUserRepository userRepository,
        IIdentityUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _organizationRepository = organizationRepository;
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<OrganizationSummaryDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var organizations = await _organizationRepository.ListAsync(cancellationToken);

        var result = new List<OrganizationSummaryDto>();
        foreach (var organization in organizations)
        {
            result.Add(OrganizationSummaryDto.From(organization));
        }

        return result;
    }

    public async Task<OrganizationDto> GetAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await LoadAsync(organizationId, cancellationToken);
        return await ToDtoAsync(organization, cancellationToken);
    }

    public async Task<OrganizationDto> UpdateAsync(Guid organizationId, SaveOrganizationRequest request, CancellationToken cancellationToken)
    {
        var organization = await LoadAsync(organizationId, cancellationToken);

        var contactPhone = PhoneNumber.Normalize(request.ContactPhone);
        if (contactPhone == null)
        {
            throw new BadRequestException("phone.invalid", "Enter a Bangladeshi mobile number, e.g. 01712345678.");
        }

        organization.ChangeDetails(request.Name, request.Type, contactPhone, request.DeliveryAddress, request.Area, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(organization, cancellationToken);
    }

    public async Task<OrganizationDto> ChangeMarketAsync(Guid organizationId, ChangeMarketRequest request, CancellationToken cancellationToken)
    {
        var organization = await LoadAsync(organizationId, cancellationToken);

        organization.ChangeMarket(request.Market, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await ToDtoAsync(organization, cancellationToken);
    }

    private async Task<Organization> LoadAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await _organizationRepository.GetByIdAsync(organizationId, cancellationToken);
        if (organization == null)
        {
            throw new NotFoundException("organization.not_found", "There is no organization with this id.");
        }

        return organization;
    }

    private async Task<OrganizationDto> ToDtoAsync(Organization organization, CancellationToken cancellationToken)
    {
        var userIds = organization.Members.Select(m => m.UserId).ToList();
        var users = await _userRepository.ListByIdsAsync(userIds, cancellationToken);

        var phoneNumbers = users.ToDictionary(u => u.Id, u => u.PhoneNumber);
        return OrganizationDto.From(organization, phoneNumbers, callerUserId: null);
    }
}
