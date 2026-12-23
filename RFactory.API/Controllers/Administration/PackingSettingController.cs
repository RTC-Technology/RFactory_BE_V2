using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.Administration;

/// <summary>
/// Thiết lập nghiệp vụ Đóng gói & Cấu trúc mã vạch/QR đóng gói.
/// </summary>
[ApiController]
[Route("api/settings/packing")]
[Authorize]
public class PackingSettingController : ControllerBase
{
    private readonly ISystemSettingService _settingService;

    public PackingSettingController(ISystemSettingService settingService)
    {
        _settingService = settingService;
    }

    private string CurrentUser => User.Identity?.Name ?? "SYSTEM";

    [HttpGet]
    [RequirePermission(PermissionCodes.Settings.View)]
    public async Task<ActionResult<ApiResponse<PackingSettingsDto>>> GetPackingSettings(CancellationToken ct)
    {
        var dto = await _settingService.GetPackingSettingsAsync(ct);
        return Ok(ApiResponseFactory.Success(dto));
    }

    [HttpGet("active")]
    public async Task<ActionResult<ApiResponse<PackingSettingsDto>>> GetActivePackingSettings(CancellationToken ct)
    {
        var dto = await _settingService.GetPackingSettingsAsync(ct);
        return Ok(ApiResponseFactory.Success(dto));
    }

    [HttpPut]
    [RequirePermission(PermissionCodes.Settings.Edit)]
    public async Task<ActionResult<ApiResponse<PackingSettingsDto>>> UpdatePackingSettings(
        [FromBody] UpdatePackingSettingsRequest request,
        CancellationToken ct)
    {
        var dto = await _settingService.UpdatePackingSettingsAsync(request, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(dto, "Đã lưu thiết lập nghiệp vụ Đóng gói."));
    }

    [HttpGet("barcode-config")]
    public async Task<ActionResult<ApiResponse<PackingBarcodeConfigDto>>> GetBarcodeConfig(CancellationToken ct)
    {
        var dto = await _settingService.GetPackingBarcodeConfigAsync(ct);
        return Ok(ApiResponseFactory.Success(dto));
    }

    [HttpPut("barcode-config")]
    [RequirePermission(PermissionCodes.LabelTemplate.Edit)]
    public async Task<ActionResult<ApiResponse<PackingBarcodeConfigDto>>> UpdateBarcodeConfig(
        [FromBody] UpdatePackingBarcodeConfigRequest request,
        CancellationToken ct)
    {
        var dto = await _settingService.UpdatePackingBarcodeConfigAsync(request, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(dto, "Đã lưu thiết lập cấu trúc mã vạch / mã QR đóng gói."));
    }
}
