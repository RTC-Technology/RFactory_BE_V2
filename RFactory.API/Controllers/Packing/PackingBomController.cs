using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.Packing.DTOs;
using RFactory.Application.Modules.Packing.Services;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.Packing;

[ApiController]
[Route("api/packing-boms")]
[Authorize]
public class PackingBomController : ControllerBase
{
    private readonly IPackingBomService _service;

    public PackingBomController(IPackingBomService service)
    {
        _service = service;
    }

    private string CurrentUser => User.Identity?.Name ?? "SYSTEM";

    [HttpGet]
    [RequirePermission(PermissionCodes.PackingBom.View)]
    public async Task<ActionResult<ApiResponse<List<PackingBomDto>>>> GetAll(
        [FromQuery] PackingBomFilterDto filter,
        CancellationToken ct)
    {
        var items = await _service.GetAllAsync(filter, ct);
        return Ok(ApiResponseFactory.Success(items));
    }

    [HttpGet("next-code")]
    [RequirePermission(PermissionCodes.PackingBom.View)]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode(CancellationToken ct)
    {
        var code = await _service.GetNextBomCodeAsync(ct);
        return Ok(ApiResponseFactory.Success(code));
    }

    [HttpGet("default-for-product/{productId:long}")]
    [RequirePermission(PermissionCodes.PackingBom.View)]
    public async Task<ActionResult<ApiResponse<PackingBomDto?>>> GetDefaultForProduct(
        ulong productId,
        [FromQuery] ulong? prePackUnitId,
        CancellationToken ct)
    {
        var bom = await _service.GetDefaultForProductAsync(productId, prePackUnitId, ct);
        return Ok(ApiResponseFactory.Success(bom));
    }

    [HttpGet("{id:long}")]
    [RequirePermission(PermissionCodes.PackingBom.View)]
    public async Task<ActionResult<ApiResponse<PackingBomDto>>> GetById(ulong id, CancellationToken ct)
    {
        var item = await _service.GetByIdAsync(id, ct);
        if (item is null)
        {
            return NotFound(ApiResponseFactory.Fail($"Packing BOM #{id} not found.", HttpStatusCode.NotFound));
        }
        return Ok(ApiResponseFactory.Success(item));
    }

    [HttpPost]
    [RequirePermission(PermissionCodes.PackingBom.Add)]
    public async Task<ActionResult<ApiResponse<PackingBomDto>>> Create(
        [FromBody] SavePackingBomRequest request,
        CancellationToken ct)
    {
        var created = await _service.CreateAsync(request, CurrentUser, ct);
        return StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(created));
    }

    [HttpPut("{id:long}")]
    [RequirePermission(PermissionCodes.PackingBom.Edit)]
    public async Task<ActionResult<ApiResponse<PackingBomDto>>> Update(
        ulong id,
        [FromBody] SavePackingBomRequest request,
        CancellationToken ct)
    {
        var updated = await _service.UpdateAsync(id, request, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(updated));
    }

    [HttpPost("{id:long}/clone")]
    [RequirePermission(PermissionCodes.PackingBom.Add)]
    public async Task<ActionResult<ApiResponse<PackingBomDto>>> Clone(ulong id, CancellationToken ct)
    {
        var cloned = await _service.CloneAsync(id, CurrentUser, ct);
        return StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(cloned));
    }

    [HttpPut("{id:long}/active")]
    [RequirePermission(PermissionCodes.PackingBom.Edit)]
    public async Task<ActionResult<ApiResponse<PackingBomDto>>> ToggleActive(
        ulong id,
        [FromBody] TogglePackingBomActiveRequest request,
        CancellationToken ct)
    {
        var updated = await _service.ToggleActiveAsync(id, request.IsActive, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(updated));
    }

    [HttpDelete("{id:long}")]
    [RequirePermission(PermissionCodes.PackingBom.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(ulong id, CancellationToken ct)
    {
        var deleted = await _service.DeleteAsync(id, ct);
        if (!deleted)
        {
            return NotFound(ApiResponseFactory.Fail($"Packing BOM #{id} not found.", HttpStatusCode.NotFound));
        }
        return Ok(ApiResponseFactory.Success(true));
    }

    [HttpGet("export")]
    [RequirePermission(PermissionCodes.PackingBom.View)]
    public async Task<IActionResult> ExportExcel(
        [FromQuery] PackingBomFilterDto filter,
        CancellationToken ct)
    {
        var bytes = await _service.ExportExcelAsync(filter, ct);
        var fileName = $"DinhMucDongGoi_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
        return File(bytes, QualityExcelExportHelper.ExcelContentType, fileName);
    }
}
