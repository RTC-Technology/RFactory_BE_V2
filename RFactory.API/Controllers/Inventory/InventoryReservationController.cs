using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.Inventory.DTOs;
using RFactory.Application.Modules.Inventory.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.Inventory
{
    [Route("api/inventory/reservation")]
    [ApiController]
    [Authorize]
    public class InventoryReservationController : ControllerBase
    {
        private readonly IInventoryReservationService _service;

        public InventoryReservationController(IInventoryReservationService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.InventoryReservations.View)]
        public async Task<ActionResult<ApiResponse<List<InventoryReservationDto>>>> GetAll(CancellationToken ct)
        {
            var items = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(items));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.InventoryReservations.View)]
        public async Task<ActionResult<ApiResponse<InventoryReservationDto>>> GetById(ulong id, CancellationToken ct)
        {
            var item = await _service.GetByIdAsync(id, ct);
            if (item is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Inventory Reservation {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(item));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.InventoryReservations.Add)]
        public async Task<ActionResult<ApiResponse<InventoryReservationDto>>> Create(InventoryReservationRequest request, CancellationToken ct)
        {
            var result = await _service.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.InventoryReservations.Edit)]
        public async Task<ActionResult<ApiResponse<InventoryReservationDto>>> Update(ulong id, InventoryReservationRequest request, CancellationToken ct)
        {
            var result = await _service.UpdateAsync(id, request, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpDelete("{id:long}")]
        [RequirePermission(PermissionCodes.InventoryReservations.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Inventory reservation deleted."));
        }
    }
}
