using FosolHat.Application.Settings.Dtos;
using FosolHat.Application.Settings.Services;
using FosolHat.Application.Common;
using FosolHat.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FosolHat.Api.Controllers.Settings;

/// <summary>
/// Runtime settings: switch features on or off and change limits without a restart. Admins only.
/// The list of settings comes from the modules' code; admins can change values, not add settings.
/// </summary>
[ApiController]
[Route("admin/settings")]
[Authorize(Roles = Roles.Admin)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminSettingsController : ControllerBase
{
    private readonly ISettingsAdminService _settingsAdminService;

    public AdminSettingsController(ISettingsAdminService settingsAdminService)
    {
        _settingsAdminService = settingsAdminService;
    }

    /// <summary>Lists every setting with its current value, default, allowed range and description.</summary>
    [HttpGet]
    [ProducesResponseType<List<SettingDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<SettingDto>>> GetAll(CancellationToken cancellationToken)
    {
        var settings = await _settingsAdminService.GetAllAsync(cancellationToken);
        return Ok(settings);
    }

    /// <summary>Gets one setting.</summary>
    /// <param name="key">E.g. "identity.otp.enabled".</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    /// <response code="404">`setting.not_found`: no module declares this key.</response>
    [HttpGet("{key}")]
    [ProducesResponseType<SettingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SettingDto>> Get(string key, CancellationToken cancellationToken)
    {
        var setting = await _settingsAdminService.GetAsync(key, cancellationToken);
        return Ok(setting);
    }

    /// <summary>Changes a setting. It takes effect within 30 seconds. Every change is written to the log with the admin's id.</summary>
    /// <param name="key">E.g. "identity.otp.enabled".</param>
    /// <param name="request">The new value.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    /// <response code="400">`setting.invalid_value`: not true/false, not a whole number, or outside the allowed range.</response>
    /// <response code="404">`setting.not_found`: no module declares this key.</response>
    [HttpPut("{key}")]
    [ProducesResponseType<SettingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SettingDto>> Update(string key, UpdateSettingRequest request, CancellationToken cancellationToken)
    {
        var setting = await _settingsAdminService.UpdateAsync(key, request, cancellationToken);
        return Ok(setting);
    }

    /// <summary>Resets a setting to its default value from code.</summary>
    /// <param name="key">E.g. "identity.otp.enabled".</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    /// <response code="404">`setting.not_found`: no module declares this key.</response>
    [HttpDelete("{key}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reset(string key, CancellationToken cancellationToken)
    {
        await _settingsAdminService.ResetAsync(key, cancellationToken);
        return NoContent();
    }
}
