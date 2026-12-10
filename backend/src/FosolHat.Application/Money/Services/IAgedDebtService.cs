using FosolHat.Application.Money.Dtos;

namespace FosolHat.Application.Money.Services;

/// <summary>The aged-debt report for ops: who owes what, and for how long.</summary>
public interface IAgedDebtService
{
    /// <summary>Every buyer whose wallet is below zero, with the debt split by age, largest debt first.</summary>
    Task<AgedDebtReportDto> GetReportAsync(CancellationToken cancellationToken);
}
