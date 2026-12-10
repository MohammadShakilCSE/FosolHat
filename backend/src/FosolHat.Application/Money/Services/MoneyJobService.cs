using System.Globalization;
using FosolHat.Application.Common;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Money.Services;

public class MoneyJobService : IMoneyJobService
{
    // How far back the job looks. Deliveries are normally charged within a minute; this only covers a long outage.
    private static readonly TimeSpan LookBack = TimeSpan.FromDays(30);

    private readonly ILedgerRepository _ledgerRepository;
    private readonly IDeliveryLookup _deliveryLookup;
    private readonly IComplaintLookup _complaintLookup;
    private readonly IMoneyUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<MoneyJobService> _logger;

    public MoneyJobService(
        ILedgerRepository ledgerRepository,
        IDeliveryLookup deliveryLookup,
        IComplaintLookup complaintLookup,
        IMoneyUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<MoneyJobService> logger)
    {
        _ledgerRepository = ledgerRepository;
        _deliveryLookup = deliveryLookup;
        _complaintLookup = complaintLookup;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> ChargeDeliveredOrdersAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var delivered = await _deliveryLookup.ListDeliveredAsync(now - LookBack, cancellationToken);
        if (delivered.Count == 0)
        {
            return 0;
        }

        var alreadyCharged = await _ledgerRepository.ListExistingReferencesAsync(
            JournalType.DeliveryCharge, delivered.Select(d => d.DeliveryId).ToList(), cancellationToken);

        var charged = 0;
        foreach (var delivery in delivered)
        {
            // Nothing to charge when the buyer refused everything.
            if (alreadyCharged.Contains(delivery.DeliveryId) || delivery.DeliveredTotal <= 0)
            {
                continue;
            }

            var date = BangladeshTime.LocalDate(delivery.DeliveredAt).ToString("d MMM yyyy", CultureInfo.InvariantCulture);
            _ledgerRepository.Add(Journal.DeliveryCharge(
                delivery.OrganizationId, delivery.DeliveryId, delivery.DeliveredTotal, $"Delivery on {date}", now));
            charged++;
        }

        if (charged > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Charged {Count} delivered orders to buyers' wallets", charged);
        }

        return charged;
    }

    public async Task<int> CreditComplaintsAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var resolved = await _complaintLookup.ListResolvedAsync(now - LookBack, cancellationToken);
        var credited = resolved.Where(c => c.IsCredited && c.CreditAmount > 0).ToList();
        if (credited.Count == 0)
        {
            return 0;
        }

        var alreadyBooked = await _ledgerRepository.ListExistingReferencesAsync(
            JournalType.ComplaintCredit, credited.Select(c => c.ComplaintId).ToList(), cancellationToken);

        var booked = 0;
        foreach (var complaint in credited)
        {
            if (alreadyBooked.Contains(complaint.ComplaintId))
            {
                continue;
            }

            _ledgerRepository.Add(Journal.ComplaintCredit(
                complaint.OrganizationId, complaint.ComplaintId, complaint.CreditAmount!.Value,
                $"Complaint credit: {complaint.ProductNameEn}", now));
            booked++;
        }

        if (booked > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Credited {Count} complaints to buyers' wallets", booked);
        }

        return booked;
    }
}
