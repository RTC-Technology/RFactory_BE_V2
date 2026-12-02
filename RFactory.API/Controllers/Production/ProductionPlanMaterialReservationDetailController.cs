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
    [Route("api/production-plan/material-reservation/details")]
    [ApiController]
    [Authorize]
    public class ProductionPlanMaterialReservationDetailController : ControllerBase
    {
        private readonly IProductionPlanMaterialReservationDetailService _service;

        public ProductionPlanMaterialReservationDetailController(IProductionPlanMaterialReservationDetailService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservationDetail.View)]
        public async Task<ActionResult<ApiResponse<List<ProductionPlanMaterialReservationDetailDto>>>> GetAll(CancellationToken ct)
        {
            var items = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(items));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservationDetail.View)]
        public async Task<ActionResult<ApiResponse<ProductionPlanMaterialReservationDetailDto>>> GetById(ulong id, CancellationToken ct)
        {
            var item = await _service.GetByIdAsync(id, ct);
            if (item is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Production plan material reservation detail {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(item));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservationDetail.Add)]
        public async Task<ActionResult<ApiResponse<ProductionPlanMaterialReservationDetailDto>>> Create(ProductionPlanMaterialReservationDetailRequest request, CancellationToken ct)
        {
            var result = await _service.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservationDetail.Edit)]
        public async Task<ActionResult<ApiResponse<ProductionPlanMaterialReservationDetailDto>>> Update(ulong id, ProductionPlanMaterialReservationDetailRequest request, CancellationToken ct)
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
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservationDetail.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Production plan material reservation detail deleted."));
        }

    }
}
