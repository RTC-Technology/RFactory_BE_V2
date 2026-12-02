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
    [Route("api/production-plan/calculation")]
    [ApiController]
    [Authorize]

    public class ProductionPlanCalculationController : ControllerBase
    {
        private readonly IProductionPlanCalculationService _service;

        public ProductionPlanCalculationController(IProductionPlanCalculationService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.ProductionPlanCalculation.View)]
        public async Task<ActionResult<ApiResponse<List<ProductionPlanCalculationDto>>>> GetAll(CancellationToken ct)
        {
            var items = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(items));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionPlanCalculation.View)]
        public async Task<ActionResult<ApiResponse<ProductionPlanCalculationDto>>> GetById(ulong id, CancellationToken ct)
        {
            var item = await _service.GetByIdAsync(id, ct);
            if (item is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Production plan calculation {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(item));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.ProductionPlanCalculation.Add)]
        public async Task<ActionResult<ApiResponse<ProductionPlanCalculationDto>>> Create(ProductionPlanCalculationRequest request, CancellationToken ct)
        {
            var result = await _service.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionPlanCalculation.Edit)]
        public async Task<ActionResult<ApiResponse<ProductionPlanCalculationDto>>> Update(ulong id, ProductionPlanCalculationRequest request, CancellationToken ct)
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
        [RequirePermission(PermissionCodes.ProductionPlanCalculation.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Production plan deleted."));
        }

        [HttpPost("execute")]
        [RequirePermission(PermissionCodes.ProductionPlanCalculation.Execute)]
        public async Task<ActionResult<ApiResponse<ProductionPlanCalculationDto>>> Calculate(List<ProductionPlanCalculationRequest> requests, CancellationToken ct)
        {
            try
            {
                var result = await _service.CalculateBatchAsync(requests, ct);
                if (!result.Succeeded)
                {
                    return BadRequest(ApiResponseFactory.Fail(result.Error!));
                }

                return Ok(ApiResponseFactory.Success(result.Data));
            }
            catch (Exception ex)
            {

                throw;
            }
        }
    }
}
