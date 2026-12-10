using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FosolHat.Application.Money.Services;

public class OnlineTopUpService : IOnlineTopUpService
{
    private readonly IOnlineTopUpRepository _topUpRepository;
    private readonly IMoneyUnitOfWork _unitOfWork;
    private readonly OnlineTopUpChecker _checker;
    private readonly IEnumerable<IPaymentGateway> _gateways;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly ICurrentUser _currentUser;
    private readonly OnlinePaymentSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OnlineTopUpService> _logger;

    public OnlineTopUpService(
        IOnlineTopUpRepository topUpRepository,
        IMoneyUnitOfWork unitOfWork,
        OnlineTopUpChecker checker,
        IEnumerable<IPaymentGateway> gateways,
        IOrganizationLookup organizationLookup,
        ICurrentUser currentUser,
        IOptions<OnlinePaymentSettings> settings,
        TimeProvider timeProvider,
        ILogger<OnlineTopUpService> logger)
    {
        _topUpRepository = topUpRepository;
        _unitOfWork = unitOfWork;
        _checker = checker;
        _gateways = gateways;
        _organizationLookup = organizationLookup;
        _currentUser = currentUser;
        _settings = settings.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public TopUpOptionsDto GetOptions()
    {
        var providers = _gateways.Select(gateway => gateway.Provider).OrderBy(provider => provider).ToList();
        return new TopUpOptionsDto(providers, OnlineTopUp.MinAmount, OnlineTopUp.MaxAmount);
    }

    public async Task<StartTopUpResultDto> StartAsync(StartTopUpRequest request, CancellationToken cancellationToken)
    {
        var organization = await GetMyOrganizationAsync(cancellationToken);

        var gateway = _checker.FindGateway(request.Provider);
        if (gateway == null)
        {
            throw new BadRequestException("top_up.provider_off", "This payment method is not available right now.");
        }

        var topUp = new OnlineTopUp(organization.Id, _currentUser.UserId!.Value, request.Provider, request.Amount, _timeProvider.GetUtcNow());

        // Save first: if the provider call works but we crash afterwards, the job still finds the top-up.
        _topUpRepository.Add(topUp);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        PaymentStartResult started;
        try
        {
            started = await gateway.StartAsync(new PaymentStartRequest(topUp.Id, topUp.Amount, ReturnUrl(topUp.Id, request.Language)), cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Online top-up {TopUpId}: {Provider} could not start the payment", topUp.Id, topUp.Provider);
            topUp.Fail("Could not start: " + exception.Message, _timeProvider.GetUtcNow());
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            throw new ServiceUnavailableException("top_up.provider_unavailable", "The payment service isn't answering right now. Please try again in a few minutes.");
        }

        topUp.SetProviderPaymentId(started.ProviderPaymentId);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new StartTopUpResultDto(topUp.Id, started.RedirectUrl);
    }

    public async Task<OnlineTopUpDto> ConfirmAsync(Guid topUpId, ConfirmTopUpRequest request, CancellationToken cancellationToken)
    {
        var organization = await GetMyOrganizationAsync(cancellationToken);

        var topUp = await _topUpRepository.GetByIdAsync(topUpId, cancellationToken);

        // Another organization's top-up looks like one that doesn't exist.
        if (topUp == null || topUp.OrganizationId != organization.Id)
        {
            throw new NotFoundException("top_up.not_found", "This top-up doesn't exist.");
        }

        // Reloading the return page must not ask the provider again (bKash only lets us finish a payment once).
        if (topUp.Status != OnlineTopUpStatus.Pending)
        {
            return OnlineTopUpDto.From(topUp);
        }

        try
        {
            await _checker.CheckAsync(topUp, request.ReturnedStatus, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The top-up stays pending; the background job asks the provider again in a few minutes.
            _logger.LogWarning(exception, "Online top-up {TopUpId}: could not check with {Provider}", topUp.Id, topUp.Provider);
            throw new ServiceUnavailableException("top_up.provider_unavailable", "The payment service isn't answering right now. Your payment will show in a few minutes.");
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return OnlineTopUpDto.From(topUp);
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

    // English pages have no language prefix ("/wallet"); Bangla pages start with "/bn".
    private string ReturnUrl(Guid topUpId, string language)
    {
        var languagePrefix = language == "bn" ? "/bn" : "";
        return $"{_settings.WebsiteUrl.TrimEnd('/')}{languagePrefix}/wallet/top-up?id={topUpId}";
    }
}
