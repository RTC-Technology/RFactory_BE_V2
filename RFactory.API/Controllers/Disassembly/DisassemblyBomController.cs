using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.Disassembly.DTOs;
using RFactory.Application.Modules.Disassembly.Services;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.Disassembly;

[ApiController]
[Route("api/disassembly-boms")]
[Authorize]
public class DisassemblyBomController : ControllerBase
{
    private readonly IDisassemblyBomService _service;

    public DisassemblyBomController(IDisassemblyBomService service)
    {
        _service = service;
    }

    private string CurrentUser => User.Identity?.Name ?? "SYSTEM";

    [HttpGet]
    [RequirePermission(PermissionCodes.DisassemblyBom.View)]
    public async Task<ActionResult<ApiResponse<List<DisassemblyBomDto>>>> GetAll(
        [FromQuery] DisassemblyBomFilterDto filter,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.GetAllAsync(filter, ct)));

    [HttpGet("by-recovered-product/{recoveredProductId:long}")]
    [RequirePermission(PermissionCodes.DisassemblyBom.View)]
    public async Task<ActionResult<ApiResponse<List<DisassemblyBomDto>>>> GetByRecoveredProduct(ulong recoveredProductId, CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.GetByRecoveredProductAsync(recoveredProductId, ct)));

    [HttpGet("next-code")]
    [RequirePermission(PermissionCodes.DisassemblyBom.View)]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode(CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.GetNextBomCodeAsync(ct)));

    [HttpGet("{id:long}")]
    [RequirePermission(PermissionCodes.DisassemblyBom.View)]
    public async Task<ActionResult<ApiResponse<DisassemblyBomDto>>> GetById(ulong id, CancellationToken ct)
    {
        var item = await _service.GetByIdAsync(id, ct);
        if (item is null) return NotFound(ApiResponseFactory.Fail($"Disassembly BOM #{id} not found.", HttpStatusCode.NotFound));
        return Ok(ApiResponseFactory.Success(item));
    }

    [HttpPost]
    [RequirePermission(PermissionCodes.DisassemblyBom.Add)]
    public async Task<ActionResult<ApiResponse<DisassemblyBomDto>>> Create([FromBody] SaveDisassemblyBomRequest request, CancellationToken ct)
        => StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(await _service.CreateAsync(request, CurrentUser, ct)));

    [HttpPut("{id:long}")]
    [RequirePermission(PermissionCodes.DisassemblyBom.Edit)]
    public async Task<ActionResult<ApiResponse<DisassemblyBomDto>>> Update(ulong id, [FromBody] SaveDisassemblyBomRequest request, CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.UpdateAsync(id, request, CurrentUser, ct)));

    [HttpPost("{id:long}/clone")]
    [RequirePermission(PermissionCodes.DisassemblyBom.Add)]
    public async Task<ActionResult<ApiResponse<DisassemblyBomDto>>> Clone(ulong id, CancellationToken ct)
        => StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(await _service.CloneAsync(id, CurrentUser, ct)));

    [HttpPut("{id:long}/active")]
    [RequirePermission(PermissionCodes.DisassemblyBom.Edit)]
    public async Task<ActionResult<ApiResponse<DisassemblyBomDto>>> ToggleActive(
        ulong id,
        [FromBody] ToggleDisassemblyBomActiveRequest request,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.ToggleActiveAsync(id, request.IsActive, CurrentUser, ct)));

    [HttpDelete("{id:long}")]
    [RequirePermission(PermissionCodes.DisassemblyBom.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(ulong id, CancellationToken ct)
    {
        var deleted = await _service.DeleteAsync(id, ct);
        if (!deleted) return NotFound(ApiResponseFactory.Fail($"Disassembly BOM #{id} not found.", HttpStatusCode.NotFound));
        return Ok(ApiResponseFactory.Success(true));
    }

    [HttpGet("export")]
    [RequirePermission(PermissionCodes.DisassemblyBom.View)]
    public async Task<IActionResult> ExportExcel([FromQuery] DisassemblyBomFilterDto filter, CancellationToken ct)
    {
        var bytes = await _service.ExportExcelAsync(filter, ct);
        return File(bytes, QualityExcelExportHelper.ExcelContentType, $"DinhMucThaoDo_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
    }
}
