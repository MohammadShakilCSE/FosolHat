using FosolHat.Application.Cycles.Dtos;
using FosolHat.Domain.Cycles;
using FosolHat.Application.Cycles.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Cycles;

/// <summary>Weekly cycles for the ops dashboard: list them, move them to the next status, run the jobs by hand.</summary>
[ApiController]
[Route("admin/cycles")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminCyclesController : ControllerBase
{
    private readonly ICycleService _cycleService;
    private readonly ICycleJobService _cycleJobService;

    public AdminCyclesController(ICycleService cycleService, ICycleJobService cycleJobService)
    {
        _cycleService = cycleService;
        _cycleJobService = cycleJobService;
    }

    /// <summary>Lists cycles, newest first (at most 100).</summary>
    /// <param name="scheduleId">Only this schedule's cycles. Leave empty for all.</param>
    /// <param name="status">Only cycles in this status. Leave empty for all.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet]
    [ProducesResponseType<List<CycleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CycleDto>>> GetAll(
        [FromQuery] Guid? scheduleId,
        [FromQuery] CycleStatus? status,
        CancellationToken cancellationToken)
    {
        var cycles = await _cycleService.GetAllAsync(scheduleId, status, cancellationToken);
        return Ok(cycles);
    }

    /// <summary>Gets one cycle.</summary>
    /// <response code="404">`cycle.not_found`.</response>
    [HttpGet("{cycleId:guid}")]
    [ProducesResponseType<CycleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CycleDto>> Get(Guid cycleId, CancellationToken cancellationToken)
    {
        var cycle = await _cycleService.GetAsync(cycleId, cancellationToken);
        return Ok(cycle);
    }

    /// <summary>
    /// Moves the cycle to its next status: Open → Locked → Allocated → Harvesting → InTransit → Delivered → Settled.
    /// Until Supply and Fulfillment exist, ops do this by hand.
    /// </summary>
    /// <response code="404">`cycle.not_found`.</response>
    /// <response code="409">`cycle.cutoff_not_reached` (can't lock before the cut-off), `cycle.already_settled`, or `request.conflict`.</response>
    [HttpPost("{cycleId:guid}/advance")]
    [ProducesResponseType<CycleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CycleDto>> Advance(Guid cycleId, CancellationToken cancellationToken)
    {
        var cycle = await _cycleService.AdvanceAsync(cycleId, cancellationToken);
        return Ok(cycle);
    }

    /// <summary>
    /// Runs the cycle jobs now: lock cycles past their cut-off, then open due cycles.
    /// They also run automatically every minute; use this after switching the automatic jobs off, or to test. Safe to repeat.
    /// </summary>
    [HttpPost("run-jobs")]
    [ProducesResponseType<CycleJobsResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CycleJobsResultDto>> RunJobs(CancellationToken cancellationToken)
    {
        var result = await _cycleJobService.RunAllAsync(cancellationToken);
        return Ok(result);
    }
}
