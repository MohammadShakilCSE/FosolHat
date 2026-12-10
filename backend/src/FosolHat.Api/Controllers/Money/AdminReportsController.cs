using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Money;

/// <summary>Reports for ops: what each cycle sold and bought.</summary>
[ApiController]
[Route("admin/reports")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminReportsController : ControllerBase
{
    private readonly ICycleReportService _cycleReportService;

    public AdminReportsController(ICycleReportService cycleReportService)
    {
        _cycleReportService = cycleReportService;
    }

    /// <summary>
    /// One cycle's sales (what buyers accepted at the door), farmer purchases (what farmers earned for the weighed
    /// harvest) and gross margin, in total and per product, with what was ordered and whether farmers have been paid.
    /// </summary>
    /// <param name="cycleId">The cycle.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    /// <response code="404">`cycle.not_found`.</response>
    [HttpGet("cycles/{cycleId:guid}")]
    [ProducesResponseType<CycleReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CycleReportDto>> GetCycle(Guid cycleId, CancellationToken cancellationToken)
    {
        var report = await _cycleReportService.GetAsync(cycleId, cancellationToken);
        return Ok(report);
    }
}
