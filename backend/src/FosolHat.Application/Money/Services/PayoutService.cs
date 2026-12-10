using System.Globalization;
using System.Text;
using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Common;
using FosolHat.Domain.Money;

namespace FosolHat.Application.Money.Services;

public class PayoutService : IPayoutService
{
    private readonly IPayoutBatchRepository _batchRepository;
    private readonly ILedgerRepository _ledgerRepository;
    private readonly IFarmerEarningsLookup _farmerEarningsLookup;
    private readonly ICycleLookup _cycleLookup;
    private readonly ICurrentUser _currentUser;
    private readonly IMoneyUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public PayoutService(
        IPayoutBatchRepository batchRepository,
        ILedgerRepository ledgerRepository,
        IFarmerEarningsLookup farmerEarningsLookup,
        ICycleLookup cycleLookup,
        ICurrentUser currentUser,
        IMoneyUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _batchRepository = batchRepository;
        _ledgerRepository = ledgerRepository;
        _farmerEarningsLookup = farmerEarningsLookup;
        _cycleLookup = cycleLookup;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<List<PayoutBatchDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var batches = await _batchRepository.ListAsync(cancellationToken);

        var result = new List<PayoutBatchDto>();
        foreach (var batch in batches)
        {
            result.Add(PayoutBatchDto.From(batch, await GetCycleNameAsync(batch.CycleId, cancellationToken)));
        }

        return result;
    }

    public async Task<PayoutBatchDto> GetAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await LoadBatchAsync(batchId, cancellationToken);
        return PayoutBatchDto.From(batch, await GetCycleNameAsync(batch.CycleId, cancellationToken));
    }

    public async Task<PayoutBatchDto> CreateAsync(CreatePayoutBatchRequest request, CancellationToken cancellationToken)
    {
        var cycle = await _cycleLookup.GetAsync(request.CycleId, cancellationToken);
        if (cycle == null)
        {
            throw new NotFoundException("cycle.not_found", "There is no cycle with this id.");
        }

        if (await _batchRepository.ExistsForCycleAsync(cycle.Id, cancellationToken))
        {
            throw new BusinessRuleException(
                "payout_batch.already_exists", "This week already has a payout batch. Delete the draft to build it again.");
        }

        var earnings = await _farmerEarningsLookup.ListForCycleAsync(cycle.Id, cancellationToken);
        var farmers = new List<PayoutFarmer>();
        foreach (var earning in earnings)
        {
            farmers.Add(new PayoutFarmer(earning.FarmerId, earning.Name, earning.PhoneNumber, earning.BkashNumber, earning.HubName, earning.Amount));
        }

        var batch = new PayoutBatch(cycle.Id, farmers, GetUserId(), _timeProvider.GetUtcNow());
        _batchRepository.Add(batch);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return PayoutBatchDto.From(batch, CycleName(cycle));
    }

    public async Task DeleteAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await LoadBatchAsync(batchId, cancellationToken);

        batch.EnsureDraft();
        _batchRepository.Remove(batch);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<PayoutBatchDto> MarkPaidAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await LoadBatchAsync(batchId, cancellationToken);
        var cycleName = await GetCycleNameAsync(batch.CycleId, cancellationToken);

        // The batch and its ledger journals are saved together, in one transaction.
        var journals = batch.MarkPaid(cycleName ?? "unknown week", GetUserId(), _timeProvider.GetUtcNow());
        foreach (var journal in journals)
        {
            _ledgerRepository.Add(journal);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return PayoutBatchDto.From(batch, cycleName);
    }

    public async Task<string> BuildBkashCsvAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await LoadBatchAsync(batchId, cancellationToken);

        // Columns of the bKash bulk-payment template: wallet number, amount, reference.
        var csv = new StringBuilder();
        csv.AppendLine("Wallet,Amount,Reference");
        foreach (var payout in batch.Payouts.OrderBy(p => p.HubName).ThenBy(p => p.FarmerName))
        {
            if (payout.BkashNumber == null)
            {
                continue;
            }

            // bKash wants the local form "01712345678", not "+8801712345678".
            var wallet = payout.BkashNumber.StartsWith("+88") ? payout.BkashNumber.Substring(3) : payout.BkashNumber;
            var amount = payout.Amount.ToString("0.00", CultureInfo.InvariantCulture);
            csv.AppendLine($"{wallet},{amount},FosolHat {payout.Id.ToString()[..8]}");
        }

        return csv.ToString();
    }

    private async Task<PayoutBatch> LoadBatchAsync(Guid batchId, CancellationToken cancellationToken)
    {
        var batch = await _batchRepository.GetByIdAsync(batchId, cancellationToken);
        if (batch == null)
        {
            throw new NotFoundException("payout_batch.not_found", "There is no payout batch with this id.");
        }

        return batch;
    }

    private async Task<string?> GetCycleNameAsync(Guid cycleId, CancellationToken cancellationToken)
    {
        var cycle = await _cycleLookup.GetAsync(cycleId, cancellationToken);
        return cycle == null ? null : CycleName(cycle);
    }

    private static string CycleName(CycleInfo cycle)
    {
        return $"{cycle.ScheduleName} · {cycle.OpenDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}";
    }

    private Guid GetUserId()
    {
        // The controller only lets logged-in ops in, so this only happens if it is called from somewhere else.
        if (_currentUser.UserId == null)
        {
            throw new UnauthorizedException("auth.not_logged_in", "Log in first.");
        }

        return _currentUser.UserId.Value;
    }
}
