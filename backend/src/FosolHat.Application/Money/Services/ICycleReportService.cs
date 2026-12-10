using FosolHat.Application.Money.Dtos;

namespace FosolHat.Application.Money.Services;

/// <summary>Reports for ops: sales and farmer purchases per cycle.</summary>
public interface ICycleReportService
{
    /// <summary>
    /// The cycle's sales, farmer purchases and gross margin, in total and per product.
    /// Throws NotFoundException (cycle.not_found).
    /// </summary>
    Task<CycleReportDto> GetAsync(Guid cycleId, CancellationToken cancellationToken);
}
