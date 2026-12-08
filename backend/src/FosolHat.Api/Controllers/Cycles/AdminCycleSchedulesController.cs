using FosolHat.Application.Cycles.Dtos;
using FosolHat.Application.Cycles.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Cycles;

/// <summary>
/// The weekly schedules that produce cycles. Ops and Admin can read them; only Admin can change them,
/// because a change moves the whole business week.
/// </summary>
[ApiController]
[Route("admin/cycle-schedules")]
[Authorize(Roles = Roles.OpsOrAdmin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminCycleSchedulesController : ControllerBase
{
    private readonly ICycleScheduleService _scheduleService;

    public AdminCycleSchedulesController(ICycleScheduleService scheduleService)
    {
        _scheduleService = scheduleService;
    }

    /// <summary>Lists all schedules, by name.</summary>
    [HttpGet]
    [ProducesResponseType<List<CycleScheduleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CycleScheduleDto>>> GetAll(CancellationToken cancellationToken)
    {
        var schedules = await _scheduleService.GetAllAsync(cancellationToken);
        return Ok(schedules);
    }

    /// <summary>Gets one schedule.</summary>
    /// <response code="404">`cycle_schedule.not_found`.</response>
    [HttpGet("{scheduleId:guid}")]
    [ProducesResponseType<CycleScheduleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CycleScheduleDto>> Get(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await _scheduleService.GetAsync(scheduleId, cancellationToken);
        return Ok(schedule);
    }

    /// <summary>Creates an active schedule (Admin only). Its first cycle opens within a minute if the open time has passed.</summary>
    /// <response code="201">Created. The Location header points to the new schedule.</response>
    /// <response code="400">Name missing or too long, unknown day name, or bad time format.</response>
    /// <response code="409">`cycle_schedule.name_taken` or `cycle_schedule.cutoff_before_open`.</response>
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType<CycleScheduleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CycleScheduleDto>> Create(SaveCycleScheduleRequest request, CancellationToken cancellationToken)
    {
        var schedule = await _scheduleService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { scheduleId = schedule.Id }, schedule);
    }

    /// <summary>Changes a schedule (Admin only). Cycles that already exist keep their dates.</summary>
    /// <response code="400">Name missing or too long, unknown day name, or bad time format.</response>
    /// <response code="404">`cycle_schedule.not_found`.</response>
    /// <response code="409">`cycle_schedule.name_taken` or `cycle_schedule.cutoff_before_open`.</response>
    [HttpPut("{scheduleId:guid}")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType<CycleScheduleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CycleScheduleDto>> Update(Guid scheduleId, SaveCycleScheduleRequest request, CancellationToken cancellationToken)
    {
        var schedule = await _scheduleService.UpdateAsync(scheduleId, request, cancellationToken);
        return Ok(schedule);
    }

    /// <summary>Stops creating new cycles from this schedule (Admin only). Existing cycles carry on.</summary>
    /// <response code="404">`cycle_schedule.not_found`.</response>
    [HttpPost("{scheduleId:guid}/deactivate")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid scheduleId, CancellationToken cancellationToken)
    {
        await _scheduleService.DeactivateAsync(scheduleId, cancellationToken);
        return NoContent();
    }

    /// <summary>Starts creating cycles from this schedule again (Admin only).</summary>
    /// <response code="404">`cycle_schedule.not_found`.</response>
    [HttpPost("{scheduleId:guid}/activate")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(Guid scheduleId, CancellationToken cancellationToken)
    {
        await _scheduleService.ActivateAsync(scheduleId, cancellationToken);
        return NoContent();
    }
}
