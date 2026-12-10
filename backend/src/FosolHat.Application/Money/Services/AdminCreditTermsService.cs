using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Domain.Money;
using Microsoft.Extensions.Logging;

namespace FosolHat.Application.Money.Services;

public class AdminCreditTermsService : IAdminCreditTermsService
{
    private readonly ICreditTermsRepository _creditTermsRepository;
    private readonly ILedgerRepository _ledgerRepository;
    private readonly WalletDtoBuilder _walletDtoBuilder;
    private readonly IOrganizationLookup _organizationLookup;
    private readonly ICurrentUser _currentUser;
    private readonly IMoneyUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AdminCreditTermsService> _logger;

    public AdminCreditTermsService(
        ICreditTermsRepository creditTermsRepository,
        ILedgerRepository ledgerRepository,
        WalletDtoBuilder walletDtoBuilder,
        IOrganizationLookup organizationLookup,
        ICurrentUser currentUser,
        IMoneyUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<AdminCreditTermsService> logger)
    {
        _creditTermsRepository = creditTermsRepository;
        _ledgerRepository = ledgerRepository;
        _walletDtoBuilder = walletDtoBuilder;
        _organizationLookup = organizationLookup;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<CreditTermsDto> SetAsync(Guid organizationId, SetCreditTermsRequest request, CancellationToken cancellationToken)
    {
        var organizations = await _organizationLookup.ListByIdsAsync([organizationId], cancellationToken);
        if (organizations.Count == 0)
        {
            throw new NotFoundException("organization.not_found", "There is no organization with this id.");
        }

        var terms = await _creditTermsRepository.GetForOrganizationAsync(organizationId, cancellationToken);
        if (terms == null)
        {
            terms = new CreditTerms(organizationId);
            _creditTermsRepository.Add(terms);
        }

        terms.Change(request.Terms, request.CreditLimit, request.PaymentDays, _currentUser.UserId!.Value, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Who gave credit, and how much, matters later: keep it in the log too.
        _logger.LogInformation(
            "Payment terms of organization {OrganizationId} set to {Terms} (limit {CreditLimit}, {PaymentDays} days) by {UserId}",
            organizationId, terms.Terms, terms.CreditLimit, terms.PaymentDays, _currentUser.UserId);

        var balance = await _ledgerRepository.GetBalanceAsync(LedgerAccount.BuyerWallet, organizationId, cancellationToken);
        return await _walletDtoBuilder.BuildTermsAsync(organizationId, balance, cancellationToken);
    }
}
