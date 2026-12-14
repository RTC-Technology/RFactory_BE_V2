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
[Route("api/disassembly-statistics")]
[Authorize]
public class DisassemblyStatisticController : ControllerBase
{
    private readonly IDisassemblyStatisticService _service;

    public DisassemblyStatisticController(IDisassemblyStatisticService service)
    {
        _service = service;
    }

    private string CurrentUser => User.Identity?.Name ?? "SYSTEM";

    [HttpGet]
    [RequirePermission(PermissionCodes.DisassemblyStatistic.View)]
    public async Task<ActionResult<ApiResponse<List<DisassemblyStatisticTicketDto>>>> GetAll(
        [FromQuery] DisassemblyStatisticFilterDto filter,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.GetAllAsync(filter, ct)));

    [HttpGet("next-code")]
    [RequirePermission(PermissionCodes.DisassemblyStatistic.View)]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode(CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.GetNextTicketNoAsync(ct)));

    [HttpGet("{id:long}")]
    [RequirePermission(PermissionCodes.DisassemblyStatistic.View)]
    public async Task<ActionResult<ApiResponse<DisassemblyStatisticTicketDto>>> GetById(ulong id, CancellationToken ct)
    {
        var item = await _service.GetByIdAsync(id, ct);
        if (item is null) return NotFound(ApiResponseFactory.Fail($"Statistic ticket #{id} not found.", HttpStatusCode.NotFound));
        return Ok(ApiResponseFactory.Success(item));
    }

    [HttpPost]
    [RequirePermission(PermissionCodes.DisassemblyStatistic.Add)]
    public async Task<ActionResult<ApiResponse<DisassemblyStatisticTicketDto>>> Create(
        [FromBody] SaveDisassemblyStatisticTicketRequest request,
        CancellationToken ct)
        => StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(await _service.CreateAsync(request, CurrentUser, ct)));

    [HttpPut("{id:long}")]
    [RequirePermission(PermissionCodes.DisassemblyStatistic.Edit)]
    public async Task<ActionResult<ApiResponse<DisassemblyStatisticTicketDto>>> Update(
        ulong id,
        [FromBody] SaveDisassemblyStatisticTicketRequest request,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.UpdateAsync(id, request, CurrentUser, ct)));

    [HttpPost("{id:long}/clone")]
    [RequirePermission(PermissionCodes.DisassemblyStatistic.Add)]
    public async Task<ActionResult<ApiResponse<DisassemblyStatisticTicketDto>>> Clone(ulong id, CancellationToken ct)
        => StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(await _service.CloneAsync(id, CurrentUser, ct)));

    [HttpDelete("{id:long}")]
    [RequirePermission(PermissionCodes.DisassemblyStatistic.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(ulong id, CancellationToken ct)
    {
        var deleted = await _service.DeleteAsync(id, ct);
        if (!deleted) return NotFound(ApiResponseFactory.Fail($"Statistic ticket #{id} not found.", HttpStatusCode.NotFound));
        return Ok(ApiResponseFactory.Success(true));
    }

    [HttpGet("export")]
    [RequirePermission(PermissionCodes.DisassemblyStatistic.View)]
    public async Task<IActionResult> ExportExcel([FromQuery] DisassemblyStatisticFilterDto filter, CancellationToken ct)
    {
        var bytes = await _service.ExportExcelAsync(filter, ct);
        return File(bytes, QualityExcelExportHelper.ExcelContentType, $"ThongKeThaoDo_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
    }
}
