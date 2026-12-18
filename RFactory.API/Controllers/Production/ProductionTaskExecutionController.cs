using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.Production.DTOs;
using RFactory.Application.Modules.Production.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.Production
{
    [Route("api/production-task/executions")]
    [ApiController]
    [Authorize]
    public class ProductionTaskExecutionController : ControllerBase
    {
        private readonly IProductionTaskExecutionService _service;

        public ProductionTaskExecutionController(IProductionTaskExecutionService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.ProductionTaskExecution.View)]
        public async Task<ActionResult<ApiResponse<List<ProductionTaskExecutionDto>>>> GetAll(CancellationToken ct)
        {
            var items = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(items));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionTaskExecution.View)]
        public async Task<ActionResult<ApiResponse<ProductionTaskExecutionDto>>> GetById(ulong id, CancellationToken ct)
        {
            var item = await _service.GetByIdAsync(id, ct);
            if (item is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Production task execution {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(item));
        }

        [HttpPost("create-range")]
        [RequirePermission(PermissionCodes.ProductionTaskExecution.Add)]
        public async Task<ActionResult<ApiResponse<List<ProductionTaskExecutionDto>>>> CreateRange(List<ProductionTaskExecutionRequest> requests, CancellationToken ct)
        {
            var result = await _service.CreateRangeAsync(requests, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionTaskExecution.Edit)]
        public async Task<ActionResult<ApiResponse<ProductionTaskExecutionDto>>> Update(ulong id, ProductionTaskExecutionRequest request, CancellationToken ct)
        {
            try
            {
                var result = await _service.UpdateAsync(id, request, ct);
                if (!result.Succeeded)
                {
                    return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
                }

                return Ok(ApiResponseFactory.Success(result.Data));
            }
            catch (Exception ex)
            {

                throw;
            }
        }

        [HttpDelete("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionTaskExecution.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Production task deleted."));
        }
    }
}
