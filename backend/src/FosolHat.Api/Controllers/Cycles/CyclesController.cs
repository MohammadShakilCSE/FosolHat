using FosolHat.Application.Cycles.Dtos;
using FosolHat.Application.Cycles.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Cycles;

/// <summary>Cycle information for the buyer website and apps.</summary>
[ApiController]
[Route("cycles")]
public class CyclesController : ControllerBase
{
    private readonly ICycleService _cycleService;

    public CyclesController(ICycleService cycleService)
    {
        _cycleService = cycleService;
    }

    /// <summary>
    /// The cycles buyers can order in right now, earliest cut-off first. Usually one; empty between a cut-off and the next opening.
    /// No login needed, so the website can show "order by Tuesday 10 pm" to visitors.
    /// </summary>
    [HttpGet("current")]
    [AllowAnonymous]
    [ProducesResponseType<List<CycleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CycleDto>>> GetCurrent(CancellationToken cancellationToken)
    {
        var cycles = await _cycleService.GetCurrentAsync(cancellationToken);
        return Ok(cycles);
    }
}
