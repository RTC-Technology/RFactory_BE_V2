using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.Quality.DTOs;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.Quality;

[ApiController]
[Route("api/inspection/requests")]
[Authorize]
public class QualityInspectionRequestController : ControllerBase
{
    private readonly IQualityInspectionRequestService _service;

    public QualityInspectionRequestController(IQualityInspectionRequestService service)
    {
        _service = service;
    }

    private string CurrentUser => User.Identity?.Name ?? "SYSTEM";

    [HttpGet]
    [RequirePermission(PermissionCodes.InspectionRequest.View)]
    public async Task<ActionResult<ApiResponse<List<QualityInspectionRequestDto>>>> GetAll(
        [FromQuery] QualityInspectionRequestFilterDto filter,
        CancellationToken ct)
    {
        var items = await _service.GetAllAsync(filter, ct);
        return Ok(ApiResponseFactory.Success(items));
    }

    [HttpGet("status-counts")]
    [RequirePermission(PermissionCodes.InspectionRequest.View)]
    public async Task<ActionResult<ApiResponse<QualityInspectionRequestStatusCountsDto>>> GetStatusCounts(
        [FromQuery] QualityInspectionRequestFilterDto filter,
        CancellationToken ct)
    {
        var counts = await _service.GetStatusCountsAsync(filter, ct);
        return Ok(ApiResponseFactory.Success(counts));
    }

    [HttpGet("next-code")]
    [RequirePermission(PermissionCodes.InspectionRequest.View)]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode(CancellationToken ct)
    {
        var code = await _service.GetNextRequestNoAsync(ct);
        return Ok(ApiResponseFactory.Success(code));
    }

    [HttpGet("{id:long}")]
    [RequirePermission(PermissionCodes.InspectionRequest.View)]
    public async Task<ActionResult<ApiResponse<QualityInspectionRequestDto>>> GetById(ulong id, CancellationToken ct)
    {
        var item = await _service.GetByIdAsync(id, ct);
        if (item is null)
        {
            return NotFound(ApiResponseFactory.Fail($"Inspection request #{id} was not found.", HttpStatusCode.NotFound));
        }
        return Ok(ApiResponseFactory.Success(item));
    }

    [HttpPost]
    [RequirePermission(PermissionCodes.InspectionRequest.Add)]
    public async Task<ActionResult<ApiResponse<QualityInspectionRequestDto>>> Create(
        [FromBody] QualityInspectionRequestSaveRequest request,
        CancellationToken ct)
    {
        var created = await _service.CreateAsync(request, CurrentUser, ct);
        return StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(created));
    }

    [HttpPut("{id:long}")]
    [RequirePermission(PermissionCodes.InspectionRequest.Edit)]
    public async Task<ActionResult<ApiResponse<QualityInspectionRequestDto>>> Update(
        ulong id,
        [FromBody] QualityInspectionRequestSaveRequest request,
        CancellationToken ct)
    {
        var updated = await _service.UpdateAsync(id, request, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(updated));
    }

    [HttpDelete("{id:long}")]
    [RequirePermission(PermissionCodes.InspectionRequest.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(ulong id, CancellationToken ct)
    {
        var deleted = await _service.DeleteAsync(id, ct);
        if (!deleted)
        {
            return NotFound(ApiResponseFactory.Fail($"Inspection request #{id} was not found.", HttpStatusCode.NotFound));
        }
        return Ok(ApiResponseFactory.Success(true));
    }

    [HttpPut("{id:long}/status")]
    [RequirePermission(PermissionCodes.InspectionRequest.Edit)]
    public async Task<ActionResult<ApiResponse<QualityInspectionRequestDto>>> ChangeStatus(
        ulong id,
        [FromBody] ChangeInspectionRequestStatusDto request,
        CancellationToken ct)
    {
        var updated = await _service.ChangeStatusAsync(id, request.Status, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(updated));
    }

    [HttpPost("{id:long}/executions")]
    [RequirePermission(PermissionCodes.InspectionExecution.Add)]
    public async Task<ActionResult<ApiResponse<CreateExecutionFromRequestResultDto>>> CreateExecution(
        ulong id,
        [FromBody] CreateExecutionFromInspectionRequestDto request,
        CancellationToken ct)
    {
        var result = await _service.CreateExecutionAsync(id, request, CurrentUser, ct);
        return StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(result));
    }

    [HttpGet("export")]
    [RequirePermission(PermissionCodes.InspectionRequest.View)]
    public async Task<IActionResult> ExportExcel(
        [FromQuery] QualityInspectionRequestFilterDto filter,
        CancellationToken ct)
    {
        var bytes = await _service.ExportExcelAsync(filter, ct);
        var fileName = $"YeuCauKiemTraChatLuong_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
        return File(bytes, QualityExcelExportHelper.ExcelContentType, fileName);
    }

    [HttpGet("{id:long}/export")]
    [RequirePermission(PermissionCodes.InspectionRequest.View)]
    public async Task<IActionResult> ExportDetailExcel(ulong id, CancellationToken ct)
    {
        var (bytes, requestNo) = await _service.ExportDetailExcelAsync(id, ct);
        var fileName = $"YeuCauKTCL_{requestNo}.xlsx";
        return File(bytes, QualityExcelExportHelper.ExcelContentType, fileName);
    }
}
