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
[Route("api/disassembly-orders")]
[Authorize]
public class DisassemblyOrderController : ControllerBase
{
    private readonly IDisassemblyOrderService _service;

    public DisassemblyOrderController(IDisassemblyOrderService service)
    {
        _service = service;
    }

    private string CurrentUser => User.Identity?.Name ?? "SYSTEM";

    [HttpGet]
    [RequirePermission(PermissionCodes.DisassemblyOrder.View)]
    public async Task<ActionResult<ApiResponse<List<DisassemblyOrderDto>>>> GetAll(
        [FromQuery] DisassemblyOrderFilterDto filter,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.GetAllAsync(filter, ct)));

    [HttpGet("status-counts")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.View)]
    public async Task<ActionResult<ApiResponse<DisassemblyOrderStatusCountsDto>>> GetStatusCounts(
        [FromQuery] DisassemblyOrderFilterDto filter,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.GetStatusCountsAsync(filter, ct)));

    [HttpGet("next-code")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.View)]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode(CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.GetNextOrderNoAsync(ct)));

    [HttpPost("source-demands")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.Add)]
    public async Task<ActionResult<ApiResponse<List<DisassemblySourceDemandLineDto>>>> GetSourceDemands(
        [FromQuery] string sourceType,
        [FromBody] List<ulong> sourceIds,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.GetSourceDemandsAsync(sourceType, sourceIds, ct)));

    [HttpPost("compute-from-demands")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.Add)]
    public async Task<ActionResult<ApiResponse<SaveDisassemblyOrderRequest>>> ComputeFromDemands(
        [FromQuery] string sourceType,
        [FromBody] List<ComputeOrderFromDemandLineRequest> lines,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.ComputeOrderFromDemandsAsync(sourceType, lines, ct)));

    [HttpGet("{id:long}")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.View)]
    public async Task<ActionResult<ApiResponse<DisassemblyOrderDto>>> GetById(ulong id, CancellationToken ct)
    {
        var item = await _service.GetByIdAsync(id, ct);
        if (item is null) return NotFound(ApiResponseFactory.Fail($"Disassembly order #{id} not found.", HttpStatusCode.NotFound));
        return Ok(ApiResponseFactory.Success(item));
    }

    [HttpPost]
    [RequirePermission(PermissionCodes.DisassemblyOrder.Add)]
    public async Task<ActionResult<ApiResponse<DisassemblyOrderDto>>> Create(
        [FromBody] SaveDisassemblyOrderRequest request,
        CancellationToken ct)
        => StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(await _service.CreateAsync(request, CurrentUser, ct)));

    [HttpPut("{id:long}")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.Edit)]
    public async Task<ActionResult<ApiResponse<DisassemblyOrderDto>>> Update(
        ulong id,
        [FromBody] SaveDisassemblyOrderRequest request,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.UpdateAsync(id, request, CurrentUser, ct)));

    [HttpPut("{id:long}/status")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.Edit)]
    public async Task<ActionResult<ApiResponse<DisassemblyOrderDto>>> ChangeStatus(
        ulong id,
        [FromBody] ChangeDisassemblyStatusRequest request,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.ChangeStatusAsync(id, request, CurrentUser, ct)));

    [HttpPut("{id:long}/operations/{operationId:long}/status")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.Edit)]
    public async Task<ActionResult<ApiResponse<DisassemblyOrderDto>>> UpdateOperationStatus(
        ulong id,
        ulong operationId,
        [FromBody] UpdateDisassemblyOperationStatusRequest request,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.UpdateOperationStatusAsync(id, operationId, request.Status, CurrentUser, ct)));

    [HttpPut("{id:long}/sources/{sourceItemId:long}/issue-status")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.Edit)]
    public async Task<ActionResult<ApiResponse<DisassemblyOrderDto>>> UpdateSourceIssueStatus(
        ulong id,
        ulong sourceItemId,
        [FromBody] UpdateDisassemblyIssueStatusRequest request,
        CancellationToken ct)
        => Ok(ApiResponseFactory.Success(await _service.UpdateSourceIssueStatusAsync(id, sourceItemId, request.IssueStatus, CurrentUser, ct)));

    [HttpDelete("{id:long}")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(ulong id, CancellationToken ct)
    {
        var deleted = await _service.DeleteAsync(id, ct);
        if (!deleted) return NotFound(ApiResponseFactory.Fail($"Disassembly order #{id} not found.", HttpStatusCode.NotFound));
        return Ok(ApiResponseFactory.Success(true));
    }

    [HttpPost("{id:long}/create-goods-issue")]
    [RequirePermission(PermissionCodes.GoodsIssue.Add)]
    public async Task<ActionResult<ApiResponse<DisassemblyWarehouseDocResultDto>>> CreateGoodsIssue(
        ulong id,
        [FromBody] CreateDisassemblyWarehouseDocRequest request,
        CancellationToken ct)
    {
        var doc = await _service.CreateGoodsIssueAsync(id, request, CurrentUser, ct);
        return StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(doc, $"Đã tạo yêu cầu xuất {doc.DocumentNo}."));
    }

    [HttpPost("{id:long}/create-qc-request")]
    [RequirePermission(PermissionCodes.InspectionRequest.Add)]
    public async Task<ActionResult<ApiResponse<DisassemblyWarehouseDocResultDto>>> CreateQcRequest(ulong id, CancellationToken ct)
    {
        var doc = await _service.CreateQcRequestAsync(id, CurrentUser, ct);
        return StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(doc, $"Đã tạo yêu cầu kiểm tra {doc.DocumentNo}."));
    }

    [HttpPost("{id:long}/create-goods-receipt")]
    [RequirePermission(PermissionCodes.GoodsReceipt.Add)]
    public async Task<ActionResult<ApiResponse<DisassemblyWarehouseDocResultDto>>> CreateGoodsReceipt(
        ulong id,
        [FromBody] CreateDisassemblyWarehouseDocRequest request,
        CancellationToken ct)
    {
        var doc = await _service.CreateGoodsReceiptAsync(id, request, CurrentUser, ct);
        return StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(doc, $"Đã tạo phiếu nhập kho {doc.DocumentNo}."));
    }

    [HttpGet("export")]
    [RequirePermission(PermissionCodes.DisassemblyOrder.View)]
    public async Task<IActionResult> ExportExcel([FromQuery] DisassemblyOrderFilterDto filter, CancellationToken ct)
    {
        var bytes = await _service.ExportExcelAsync(filter, ct);
        return File(bytes, QualityExcelExportHelper.ExcelContentType, $"LenhThaoDo_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
    }
}
