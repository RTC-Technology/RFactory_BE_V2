using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RFactory.API.Authorization;
using RFactory.Application.Modules.Product.DTOs;
using RFactory.Application.Modules.Product.Services;
using RFactory.Shared.Api;
using RFactory.Shared.Constants;

namespace RFactory.API.Controllers.Product
{
    [Route("api/[controller]")]
    [Route("api/product/bom-products")]
    [Authorize]
    public class BomProductController : ControllerBase
    {
        private readonly IBomProductService _bomProductService;

        public BomProductController(IBomProductService service)
        {
            _bomProductService = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.BomProduct.View)]
        public async Task<ActionResult<ApiResponse<List<BomProductDto>>>> GetAll(CancellationToken ct)
        {
            var items = await _bomProductService.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(items));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.BomProduct.View)]
        public async Task<ActionResult<ApiResponse<BomProductDto>>> GetById(ulong id, CancellationToken ct)
        {
            var item = await _bomProductService.GetByIdAsync(id, ct);
            if (item is null)
            {
                return NotFound(ApiResponseFactory.Fail($"BOM product {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(item));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.BomProduct.Add)]
        public async Task<ActionResult<ApiResponse<BomProductDto>>> Create(BomProductRequest request, CancellationToken ct)
        {
            var result = await _bomProductService.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.BomProduct.Edit)]
        public async Task<ActionResult<ApiResponse<BomProductDto>>> Update(ulong id, BomProductRequest request, CancellationToken ct)
        {
            var result = await _bomProductService.UpdateAsync(id, request, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpDelete("{id:long}")]
        [RequirePermission(PermissionCodes.BomProduct.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _bomProductService.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "BOM product deleted."));
        }
    }
}
