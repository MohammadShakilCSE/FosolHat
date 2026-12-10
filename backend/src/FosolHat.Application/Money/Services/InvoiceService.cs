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
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        var organization = await _organizationLookup.GetForUserAsync(_currentUser.UserId.Value, cancellationToken);
        if (organization == null)
        {
            throw new NotFoundException("wallet.no_organization", "Set up your business or household first: the wallet belongs to it.");
        }

        var today = BangladeshTime.LocalDate(_timeProvider.GetUtcNow());
        var invoices = await _invoiceRepository.ListForOrganizationAsync(organization.Id, cancellationToken);
        return invoices.Select(invoice => InvoiceDto.From(invoice, today, withLines: true)).ToList();
    }
}
