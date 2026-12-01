using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.Quality.DTOs;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.Quality
{
    [Route("api/inspection/executions")]
    [ApiController]
    [Authorize]

    public class InspectionExecutionController : ControllerBase
    {
        private readonly IInspectionExecutionService _service;

        public InspectionExecutionController(IInspectionExecutionService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.InspectionExecution.View)]
        public async Task<ActionResult<ApiResponse<List<InspectionExecutionDto>>>> GetAll(CancellationToken ct)
        {
            var items = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(items));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.InspectionExecution.View)]
        public async Task<ActionResult<ApiResponse<InspectionExecutionDto>>> GetById(ulong id, CancellationToken ct)
        {
            var item = await _service.GetByIdAsync(id, ct);
            if (item is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Inspection execution {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(item));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.InspectionExecution.Add)]
        public async Task<ActionResult<ApiResponse<InspectionExecutionDto>>> Create(InspectionExecutionRequest request, CancellationToken ct)
        {
            var result = await _service.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.InspectionExecution.Edit)]
        public async Task<ActionResult<ApiResponse<InspectionExecutionDto>>> Update(ulong id, InspectionExecutionRequest request, CancellationToken ct)
        {
            var result = await _service.UpdateAsync(id, request, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpDelete("{id:long}")]
        [RequirePermission(PermissionCodes.InspectionExecution.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Inspection execution deleted."));
        }

        [HttpGet("export")]
        [RequirePermission(PermissionCodes.InspectionExecution.View)]
        public async Task<IActionResult> ExportExcel(
            [FromQuery] ulong? inspectionPlanId,
            [FromQuery] ulong? executionId,
            CancellationToken ct)
        {
            var bytes = await _service.ExportExcelAsync(inspectionPlanId, executionId, ct);
            var fileName = executionId.HasValue
                ? $"PhieuKiemTra_{executionId.Value}.xlsx"
                : $"PhieuKiemTraChatLuong_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
            return File(bytes, QualityExcelExportHelper.ExcelContentType, fileName);
        }
    }
}
