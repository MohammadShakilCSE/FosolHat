using FosolHat.Application.Common;
using FosolHat.Application.Money.Dtos;
using FosolHat.Application.Money.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Money;

/// <summary>The aged-debt report: who owes money, and how long ago it was charged.</summary>
[ApiController]
[Route("admin/aged-debt")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminAgedDebtController : ControllerBase
{
    private readonly IAgedDebtService _agedDebtService;

    public AdminAgedDebtController(IAgedDebtService agedDebtService)
    {
        _agedDebtService = agedDebtService;
    }

    /// <summary>
    /// Every buyer whose wallet is below zero (prepaid or on credit), largest debt first. The debt is split by how long
    /// ago it was charged (0–7, 8–30, 31–60, over 60 days), assuming payments pay off the oldest charges first.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<AgedDebtReportDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AgedDebtReportDto>> Get(CancellationToken cancellationToken)
    {
        var report = await _agedDebtService.GetReportAsync(cancellationToken);
        return Ok(report);
    }
}
