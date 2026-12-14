using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.Administration;

[ApiController]
[Route("api/settings/disassembly")]
[Authorize]
public class DisassemblySettingController : ControllerBase
{
    private readonly ISystemSettingService _settingService;

    public DisassemblySettingController(ISystemSettingService settingService)
    {
        _settingService = settingService;
    }

    private string CurrentUser => User.Identity?.Name ?? "SYSTEM";

    [HttpGet]
    [RequirePermission(PermissionCodes.Settings.View)]
    public async Task<ActionResult<ApiResponse<DisassemblySettingsDto>>> Get(CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _settingService.GetDisassemblySettingsAsync(ct)));

    [HttpGet("active")]
    public async Task<ActionResult<ApiResponse<DisassemblySettingsDto>>> GetActive(CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _settingService.GetDisassemblySettingsAsync(ct)));

    [HttpPut]
    [RequirePermission(PermissionCodes.Settings.Edit)]
    public async Task<ActionResult<ApiResponse<DisassemblySettingsDto>>> Update(
        [FromBody] UpdateDisassemblySettingsRequest request,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _settingService.UpdateDisassemblySettingsAsync(request, CurrentUser, ct),
            "Đã lưu thiết lập nghiệp vụ Tháo dỡ."));
}
