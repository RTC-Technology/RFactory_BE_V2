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
    [Route("api/production-task/assignments")]
    [ApiController]
    [Authorize]
    public class ProductionTaskAssignmentController : ControllerBase
    {
        private readonly IProductionTaskAssignmentService _service;

        public ProductionTaskAssignmentController(IProductionTaskAssignmentService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.ProductionTaskAssignment.View)]
        public async Task<ActionResult<ApiResponse<List<ProductionTaskAssignmentDto>>>> GetAll(CancellationToken ct)
        {
            var items = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(items));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionTaskAssignment.View)]
        public async Task<ActionResult<ApiResponse<ProductionTaskAssignmentDto>>> GetById(ulong id, CancellationToken ct)
        {
            var item = await _service.GetByIdAsync(id, ct);
            if (item is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Production task assignment {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(item));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.ProductionTaskAssignment.Add)]
        public async Task<ActionResult<ApiResponse<ProductionTaskAssignmentDto>>> Create(ProductionTaskAssignmentRequest request, CancellationToken ct)
        {
            var result = await _service.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionTaskAssignment.Edit)]
        public async Task<ActionResult<ApiResponse<ProductionTaskAssignmentDto>>> Update(ulong id, ProductionTaskAssignmentRequest request, CancellationToken ct)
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
        [RequirePermission(PermissionCodes.ProductionTaskAssignment.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Production task assignment deleted."));
        }
    }
}
