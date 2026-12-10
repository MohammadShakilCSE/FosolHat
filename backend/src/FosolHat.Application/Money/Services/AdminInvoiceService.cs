using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Services;

public class AdminInvoiceService : IAdminInvoiceService
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IInvoiceJobService _invoiceJobService;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly TimeProvider _timeProvider;

    public AdminInvoiceService(
        IInvoiceRepository invoiceRepository,
        IInvoiceJobService invoiceJobService,
        IOrganizationLookup organizationLookup,
        TimeProvider timeProvider)
    {
        _invoiceRepository = invoiceRepository;
        _invoiceJobService = invoiceJobService;
        _organizationLookup = organizationLookup;
        _timeProvider = timeProvider;
    }

    public async Task<List<AdminInvoiceDto>> ListAsync(InvoiceStatus? status, bool overdueOnly, CancellationToken cancellationToken)
    {
        var today = BangladeshTime.LocalDate(_timeProvider.GetUtcNow());

        var invoices = await _invoiceRepository.ListAsync(overdueOnly ? InvoiceStatus.Open : status, cancellationToken);
        if (overdueOnly)
        {
            invoices = invoices.Where(invoice => invoice.IsOverdue(today)).ToList();
        }

        var organizationIds = invoices.Select(i => i.OrganizationId).Distinct().ToList();
        var organizations = await _organizationLookup.ListByIdsAsync(organizationIds, cancellationToken);
        var namesById = organizations.ToDictionary(o => o.Id, o => o.Name);

        var result = new List<AdminInvoiceDto>();
        foreach (var invoice in invoices)
        {
            namesById.TryGetValue(invoice.OrganizationId, out var name);
            result.Add(new AdminInvoiceDto(InvoiceDto.From(invoice, today, withLines: false), name));
        }

        return result;
    }

    public async Task<AdminInvoiceDetailDto> GetAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        var invoice = await _invoiceRepository.GetByIdAsync(invoiceId, cancellationToken);
        if (invoice == null)
        {
            throw new NotFoundException("invoice.not_found", "There is no invoice with this id.");
        }

        var organizations = await _organizationLookup.ListByIdsAsync([invoice.OrganizationId], cancellationToken);
        var today = BangladeshTime.LocalDate(_timeProvider.GetUtcNow());
        var organization = organizations.FirstOrDefault();
        return new AdminInvoiceDetailDto(
            InvoiceDto.From(invoice, today, withLines: true),
            organization?.Name,
            organization?.ContactPhone,
            organization?.DeliveryAddress,
            organization?.Area);
    }

    public async Task<IssueInvoicesResultDto> IssueNowAsync(CancellationToken cancellationToken)
    {
        var result = await _invoiceJobService.IssueWeeklyInvoicesAsync(cancellationToken);

        // A new invoice may already be covered by money paid in since the week ended.
        await _invoiceJobService.MarkPaidInvoicesAsync(cancellationToken);
        return result;
    }
}
