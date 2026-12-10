using FosolHat.Application.Support.Dtos;

namespace FosolHat.Application.Support.Services;

/// <summary>Ops: complaints grouped per product, hub and farmer, to find quality problems at the source.</summary>
public interface IComplaintReportService
{
    /// <summary>
    /// The report for complaints reported from <paramref name="from"/> to <paramref name="to"/> (Bangladesh dates,
    /// both included). Without dates: the last 30 days up to today. Throws BadRequestException (report.invalid_period)
    /// when <paramref name="from"/> is after <paramref name="to"/> or the period is longer than a year.
    /// </summary>
    Task<ComplaintReportDto> GetAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken);
}
