using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Money.Services;

public class OnlineTopUpJobService : IOnlineTopUpJobService
{
    // The buyer's own return normally finishes a top-up within seconds; the job only picks up the rest.
    private static readonly TimeSpan WaitBeforeChecking = TimeSpan.FromMinutes(5);

    // bKash and Nagad payment pages time out well before this.
    private static readonly TimeSpan ExpiresAfter = TimeSpan.FromHours(2);

    private readonly IOnlineTopUpRepository _topUpRepository;
    private readonly IMoneyUnitOfWork _unitOfWork;
    private readonly OnlineTopUpChecker _checker;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OnlineTopUpJobService> _logger;

    public OnlineTopUpJobService(
        IOnlineTopUpRepository topUpRepository,
        IMoneyUnitOfWork unitOfWork,
        OnlineTopUpChecker checker,
        TimeProvider timeProvider,
        ILogger<OnlineTopUpJobService> logger)
    {
        _topUpRepository = topUpRepository;
        _unitOfWork = unitOfWork;
        _checker = checker;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> CheckPendingTopUpsAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var pending = await _topUpRepository.ListPendingAsync(now - WaitBeforeChecking, cancellationToken);

        var changed = 0;
        foreach (var topUp in pending)
        {
            try
            {
                await _checker.CheckAsync(topUp, null, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // The provider is down for now: try this one again next minute, and carry on with the others.
                _logger.LogWarning(exception, "Online top-up {TopUpId}: could not check with {Provider}", topUp.Id, topUp.Provider);
            }

            if (topUp.Status == OnlineTopUpStatus.Pending && topUp.CreatedAt < now - ExpiresAfter)
            {
                topUp.Fail("Expired: not finished within 2 hours.", now);
            }

            if (topUp.Status != OnlineTopUpStatus.Pending)
            {
                changed++;
            }

            // Save after every top-up, so one that is paid is booked even if a later one fails.
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return changed;
    }
}
