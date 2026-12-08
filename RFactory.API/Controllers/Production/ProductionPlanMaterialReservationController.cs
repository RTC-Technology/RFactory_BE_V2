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
    [Route("api/production-plan/material-reservation")]
    [ApiController]
    [Authorize]
    public class ProductionPlanMaterialReservationController : ControllerBase
    {
        private readonly IProductionPlanMaterialReservationService _service;

        public ProductionPlanMaterialReservationController(IProductionPlanMaterialReservationService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservation.View)]
        public async Task<ActionResult<ApiResponse<List<ProductionPlanMaterialReservationDto>>>> GetAll(CancellationToken ct)
        {
            var items = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(items));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservation.View)]
        public async Task<ActionResult<ApiResponse<ProductionPlanMaterialReservationDto>>> GetById(ulong id, CancellationToken ct)
        {
            var item = await _service.GetByIdAsync(id, ct);
            if (item is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Production plan material reservation {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(item));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservation.Add)]
        public async Task<ActionResult<ApiResponse<ProductionPlanMaterialReservationDto>>> Create(ProductionPlanMaterialReservationRequest request, CancellationToken ct)
        {
            var result = await _service.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservation.Edit)]
        public async Task<ActionResult<ApiResponse<ProductionPlanMaterialReservationDto>>> Update(ulong id, ProductionPlanMaterialReservationRequest request, CancellationToken ct)
        {
            var result = await _service.UpdateAsync(id, request, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpDelete("{id:long}")]
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservation.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Production plan material reservation deleted."));
        }

        [HttpPost("reserve")]
        [RequirePermission(PermissionCodes.ProductionPlanMaterialReservation.Reserve)]
        public async Task<ActionResult<ApiResponse<ProductionPlanMaterialReservationDto>>> ReserveBatch(ProductionPlanMaterialReservationRequest requests, CancellationToken ct)
        {
            var result = await _service.ReserveBatchAsync(requests, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }
    }
}
