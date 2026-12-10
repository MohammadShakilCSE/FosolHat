using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Common;

namespace FosolHat.Application.Money.Services;

public class InvoiceService : IInvoiceService
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public InvoiceService(
        IInvoiceRepository invoiceRepository, IOrganizationLookup organizationLookup, ICurrentUser currentUser, TimeProvider timeProvider)
    {
        _invoiceRepository = invoiceRepository;
        _organizationLookup = organizationLookup;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<List<InvoiceDto>> GetMyInvoicesAsync(CancellationToken cancellationToken)
    {
        var organization = await GetMyOrganizationAsync(cancellationToken);

        var today = BangladeshTime.LocalDate(_timeProvider.GetUtcNow());
        var invoices = await _invoiceRepository.ListForOrganizationAsync(organization.Id, cancellationToken);
        return invoices.Select(invoice => InvoiceDto.From(invoice, today, withLines: true)).ToList();
    }

    public async Task<InvoiceDocumentDto> GetMyInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        var organization = await GetMyOrganizationAsync(cancellationToken);

        // Another buyer's invoice answers "not found" too, so ids can't be used to find out who has invoices.
        var invoice = await _invoiceRepository.GetByIdAsync(invoiceId, cancellationToken);
        if (invoice == null || invoice.OrganizationId != organization.Id)
        {
            throw new NotFoundException("invoice.not_found", "There is no invoice with this id.");
        }

        var today = BangladeshTime.LocalDate(_timeProvider.GetUtcNow());
        return new InvoiceDocumentDto(
            InvoiceDto.From(invoice, today, withLines: true),
            organization.Name, organization.DeliveryAddress, organization.Area, organization.ContactPhone);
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
            throw new NotFoundException("wallet.no_organization", "Set up your business or household first: the wallet belongs to it.");
        }

        return organization;
    }
}
