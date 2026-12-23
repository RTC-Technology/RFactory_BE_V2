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
[Route("api/packing-orders")]
[Authorize]
public class PackingOrderController : ControllerBase
{
    private readonly IPackingOrderService _service;

    public PackingOrderController(IPackingOrderService service)
    {
        _service = service;
    }

    private string CurrentUser => User.Identity?.Name ?? "SYSTEM";

    [HttpGet]
    [RequirePermission(PermissionCodes.PackingOrder.View)]
    public async Task<ActionResult<ApiResponse<List<PackingOrderDto>>>> GetAll(
        [FromQuery] PackingOrderFilterDto filter,
        CancellationToken ct)
    {
        var items = await _service.GetAllAsync(filter, ct);
        return Ok(ApiResponseFactory.Success(items));
    }

    [HttpGet("status-counts")]
    [RequirePermission(PermissionCodes.PackingOrder.View)]
    public async Task<ActionResult<ApiResponse<PackingOrderStatusCountsDto>>> GetStatusCounts(
        [FromQuery] PackingOrderFilterDto filter,
        CancellationToken ct)
    {
        var counts = await _service.GetStatusCountsAsync(filter, ct);
        return Ok(ApiResponseFactory.Success(counts));
    }

    [HttpGet("next-code")]
    [RequirePermission(PermissionCodes.PackingOrder.View)]
    public async Task<ActionResult<ApiResponse<string>>> GetNextCode(CancellationToken ct)
    {
        var code = await _service.GetNextOrderNoAsync(ct);
        return Ok(ApiResponseFactory.Success(code));
    }

    [HttpPost("prefill-from-production-orders")]
    [RequirePermission(PermissionCodes.PackingOrder.Add)]
    public async Task<ActionResult<ApiResponse<SavePackingOrderRequest>>> PrefillFromProductionOrders(
        [FromBody] List<ulong> productionOrderIds,
        CancellationToken ct)
    {
        var draft = await _service.PrefillFromProductionOrdersAsync(productionOrderIds, ct);
        return Ok(ApiResponseFactory.Success(draft));
    }

    [HttpGet("packages/lookup")]
    [RequirePermission(PermissionCodes.PackingExecution.View)]
    public async Task<ActionResult<ApiResponse<PackingOrderPackageDto?>>> LookupPackage(
        [FromQuery] string payload,
        CancellationToken ct)
    {
        var pkg = await _service.LookupPackageByPayloadAsync(payload, ct);
        return Ok(ApiResponseFactory.Success(pkg));
    }

    [HttpGet("{id:long}")]
    [RequirePermission(PermissionCodes.PackingOrder.View)]
    public async Task<ActionResult<ApiResponse<PackingOrderDto>>> GetById(ulong id, CancellationToken ct)
    {
        var item = await _service.GetByIdAsync(id, ct);
        if (item is null)
        {
            return NotFound(ApiResponseFactory.Fail($"Packing order #{id} not found.", HttpStatusCode.NotFound));
        }
        return Ok(ApiResponseFactory.Success(item));
    }

    [HttpPost]
    [RequirePermission(PermissionCodes.PackingOrder.Add)]
    public async Task<ActionResult<ApiResponse<PackingOrderDto>>> Create(
        [FromBody] SavePackingOrderRequest request,
        CancellationToken ct)
    {
        var created = await _service.CreateAsync(request, CurrentUser, ct);
        return StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(created));
    }

    [HttpPut("{id:long}")]
    [RequirePermission(PermissionCodes.PackingOrder.Edit)]
    public async Task<ActionResult<ApiResponse<PackingOrderDto>>> Update(
        ulong id,
        [FromBody] SavePackingOrderRequest request,
        CancellationToken ct)
    {
        var updated = await _service.UpdateAsync(id, request, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(updated));
    }

    [HttpPut("{id:long}/status")]
    [RequirePermission(PermissionCodes.PackingOrder.Edit)]
    public async Task<ActionResult<ApiResponse<PackingOrderDto>>> ChangeStatus(
        ulong id,
        [FromBody] ChangePackingOrderStatusRequest request,
        CancellationToken ct)
    {
        var updated = await _service.ChangeStatusAsync(id, request.Status, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(updated));
    }

    [HttpDelete("{id:long}")]
    [RequirePermission(PermissionCodes.PackingOrder.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(ulong id, CancellationToken ct)
    {
        var deleted = await _service.DeleteAsync(id, ct);
        if (!deleted)
        {
            return NotFound(ApiResponseFactory.Fail($"Packing order #{id} not found.", HttpStatusCode.NotFound));
        }
        return Ok(ApiResponseFactory.Success(true));
    }

    [HttpPost("{id:long}/generate-packages")]
    [RequirePermission(PermissionCodes.PackingOrder.Edit)]
    public async Task<ActionResult<ApiResponse<PackingOrderDto>>> GeneratePackages(ulong id, CancellationToken ct)
    {
        var updated = await _service.GeneratePackagesAsync(id, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(updated, "Đã sinh danh sách sản phẩm đóng gói."));
    }

    [HttpPost("{id:long}/reallocate-package-qty")]
    [RequirePermission(PermissionCodes.PackingOrder.Edit)]
    public async Task<ActionResult<ApiResponse<PackingOrderDto>>> ReallocatePackageQty(
        ulong id,
        [FromBody] ReallocatePackageQtyRequest request,
        CancellationToken ct)
    {
        var updated = await _service.ReallocatePackageQtyAsync(id, request, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(updated));
    }

    [HttpPost("{id:long}/record-results")]
    [RequirePermission(PermissionCodes.PackingExecution.Add)]
    public async Task<ActionResult<ApiResponse<PackingOrderDto>>> RecordResults(
        ulong id,
        [FromBody] RecordPackingResultsRequest request,
        CancellationToken ct)
    {
        var updated = await _service.RecordResultsAsync(id, request, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(updated, "Đã ghi nhận kết quả đóng gói."));
    }

    [HttpPost("{id:long}/packages/mark-printed")]
    [RequirePermission(PermissionCodes.PackingOrder.Edit)]
    public async Task<ActionResult<ApiResponse<PackingOrderDto>>> MarkPrinted(
        ulong id,
        [FromBody] MarkPackagesPrintedRequest request,
        CancellationToken ct)
    {
        var updated = await _service.MarkPackagesPrintedAsync(id, request, CurrentUser, ct);
        return Ok(ApiResponseFactory.Success(updated));
    }

    [HttpPost("{id:long}/create-goods-issue")]
    [RequirePermission(PermissionCodes.GoodsIssue.Add)]
    public async Task<ActionResult<ApiResponse<PackingWarehouseDocCreatedDto>>> CreateGoodsIssue(
        ulong id,
        [FromBody] CreatePackingGoodsIssueRequest request,
        CancellationToken ct)
    {
        var doc = await _service.CreateGoodsIssueAsync(id, request, CurrentUser, ct);
        return StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(doc, $"Đã tạo yêu cầu xuất vật tư {doc.DocumentNo}."));
    }

    [HttpPost("{id:long}/create-goods-receipt")]
    [RequirePermission(PermissionCodes.GoodsReceipt.Add)]
    public async Task<ActionResult<ApiResponse<PackingWarehouseDocCreatedDto>>> CreateGoodsReceipt(
        ulong id,
        [FromBody] CreatePackingGoodsReceiptRequest request,
        CancellationToken ct)
    {
        var doc = await _service.CreateGoodsReceiptAsync(id, request, CurrentUser, ct);
        return StatusCode((int)HttpStatusCode.Created, ApiResponseFactory.Success(doc, $"Đã tạo phiếu nhập kho {doc.DocumentNo}."));
    }

    [HttpGet("export")]
    [RequirePermission(PermissionCodes.PackingOrder.View)]
    public async Task<IActionResult> ExportExcel(
        [FromQuery] PackingOrderFilterDto filter,
        CancellationToken ct)
    {
        var bytes = await _service.ExportExcelAsync(filter, ct);
        var fileName = $"LenhDongGoi_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
        return File(bytes, QualityExcelExportHelper.ExcelContentType, fileName);
    }
}
