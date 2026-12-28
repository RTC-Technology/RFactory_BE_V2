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
    [Route("api/product/routing-products")]
    [ApiController]
    [Authorize]
    public class RoutingProductController : ControllerBase
    {
        private readonly IRoutingProductService _routingProductService;

        public RoutingProductController(IRoutingProductService service)
        {
            _routingProductService = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.RoutingProduct.View)]
        public async Task<ActionResult<ApiResponse<List<RoutingProductDto>>>> GetAll(CancellationToken ct)
        {
            var items = await _routingProductService.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(items));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.RoutingProduct.View)]
        public async Task<ActionResult<ApiResponse<RoutingProductDto>>> GetById(ulong id, CancellationToken ct)
        {
            var item = await _routingProductService.GetByIdAsync(id, ct);
            if (item is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Routing product {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(item));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.RoutingProduct.Add)]
        public async Task<ActionResult<ApiResponse<RoutingProductDto>>> Create(RoutingProductRequest request, CancellationToken ct)
        {
            var result = await _routingProductService.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.RoutingProduct.Edit)]
        public async Task<ActionResult<ApiResponse<RoutingProductDto>>> Update(ulong id, RoutingProductRequest request, CancellationToken ct)
        {
            var result = await _routingProductService.UpdateAsync(id, request, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpDelete("{id:long}")]
        [RequirePermission(PermissionCodes.RoutingProduct.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _routingProductService.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Routing product deleted."));
        }
    }
}
