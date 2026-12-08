using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.Administration;

/// <summary>
/// Endpoints for system-wide configuration settings (starting with QC before warehouse receipt).
/// </summary>
[ApiController]
[Route("api/settings/qc-warehouse")]
[Authorize]
public class SystemSettingController : ControllerBase
{
    private readonly ISystemSettingService _settingService;

    public SystemSettingController(ISystemSettingService settingService)
    {
        _settingService = settingService;
    }

    private string CurrentUser => User.Identity?.Name ?? "SYSTEM";

    [HttpGet]
    [RequirePermission(PermissionCodes.Settings.View)]
    public async Task<ActionResult<ApiResponse<QcWarehouseSettingsDto>>> GetQcWarehouseSettings(CancellationToken ct)
    {
        var dto = await _settingService.GetQcWarehouseSettingsAsync(ct);
        return Ok(ApiResponseFactory.Success(dto));
    }

    /// <summary>
    /// Operational read-only endpoint so ProductionOrder / InspectionExecution / GoodsReceipt screens
    /// can read active QC gate settings without requiring admin <c>settings.view</c> permission.
    /// </summary>
    [HttpGet("active")]
    public async Task<ActionResult<ApiResponse<QcWarehouseSettingsDto>>> GetActiveQcWarehouseSettings(CancellationToken ct)
    {
        var dto = await _settingService.GetQcWarehouseSettingsAsync(ct);
        return Ok(ApiResponseFactory.Success(dto));
    }

    [HttpPut]
    [RequirePermission(PermissionCodes.Settings.Edit)]
    public async Task<ActionResult<ApiResponse<QcWarehouseSettingsDto>>> UpdateQcWarehouseSettings(
        [FromBody] UpdateQcWarehouseSettingsRequest request,
        CancellationToken ct)
    {
        var dto = await _settingService.UpdateQcWarehouseSettingsAsync(request, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(dto, "Đã lưu thiết lập kiểm tra chất lượng trước nhập kho."));
    }
}
