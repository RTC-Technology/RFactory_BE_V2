using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.MasterData.DTOs;
using RFactory.Application.Modules.MasterData.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.MasterData
{
    [Route("api/master-data/unit-conversion-partners")]
    [ApiController]
    [Authorize]
    public class UnitConversionPartnerController : ControllerBase
    {
        private readonly IUnitConversionPartnerService _service;
        public UnitConversionPartnerController(IUnitConversionPartnerService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.UnitConversionPartner.View)]
        public async Task<ActionResult<ApiResponse<List<UnitConversionPartnerDto>>>> GetAll(CancellationToken ct)
        {
            var unitConversionPartners = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(unitConversionPartners));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.UnitConversionPartner.View)]
        public async Task<ActionResult<ApiResponse<UnitConversionPartnerDto>>> GetById(ulong id, CancellationToken ct)
        {
            var unitConversionPartner = await _service.GetByIdAsync(id, ct);
            if (unitConversionPartner is null)
            {
                return NotFound(ApiResponseFactory.Fail($"UnitConversionPartner {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(unitConversionPartner));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.UnitConversionPartner.Add)]
        public async Task<ActionResult<ApiResponse<UnitConversionPartnerDto>>> Create(UnitConversionPartnerRequest request, CancellationToken ct)
        {
            var result = await _service.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.UnitConversionPartner.Edit)]
        public async Task<ActionResult<ApiResponse<UnitConversionPartnerDto>>> Update(ulong id, UnitConversionPartnerRequest request, CancellationToken ct)
        {
            var result = await _service.UpdateAsync(id, request, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpDelete("{id:long}")]
        [RequirePermission(PermissionCodes.UnitConversionPartner.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Unit Conversion Partner deleted."));
        }

    }
}
