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
    [Route("api/production-task/results")]
    [ApiController]
    [Authorize]
    public class ProductionTaskResultController : ControllerBase
    {
        private readonly IProductionTaskResultService _service;

        public ProductionTaskResultController(IProductionTaskResultService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.ProductionTaskResult.View)]
        public async Task<ActionResult<ApiResponse<List<ProductionTaskResultDto>>>> GetAll(CancellationToken ct)
        {
            var items = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(items));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionTaskResult.View)]
        public async Task<ActionResult<ApiResponse<ProductionTaskResultDto>>> GetById(ulong id, CancellationToken ct)
        {
            var item = await _service.GetByIdAsync(id, ct);
            if (item is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Production task result {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(item));
        }

        [HttpPost("create-range")]
        [RequirePermission(PermissionCodes.ProductionTaskResult.Add)]
        public async Task<ActionResult<ApiResponse<List<ProductionTaskResultDto>>>> CreateRange(List<ProductionTaskResultRequest> requests, CancellationToken ct)
        {
            var result = await _service.CreateRangeAsync(requests, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionTaskResult.Edit)]
        public async Task<ActionResult<ApiResponse<ProductionTaskResultDto>>> Update(ulong id, ProductionTaskResultRequest request, CancellationToken ct)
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
        [RequirePermission(PermissionCodes.ProductionTaskResult.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Production task result deleted."));
        }
    }
}
