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
    [Route("api/master-data/work-calendar/exception-shifts")]
    [ApiController]
    [Authorize]
    public class WorkCalendarExceptionShiftController : ControllerBase
    {
        private readonly IWorkCalendarExceptionShiftService _service;

        public WorkCalendarExceptionShiftController(IWorkCalendarExceptionShiftService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.WorkCalendarExceptionShift.View)]
        public async Task<ActionResult<ApiResponse<List<WorkCalendarExceptionShiftDto>>>> GetAll(CancellationToken ct)
        {
            var assignments = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(assignments));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.WorkCalendarExceptionShift.View)]
        public async Task<ActionResult<ApiResponse<WorkCalendarExceptionShiftDto>>> GetById(ulong id, CancellationToken ct)
        {
            var assignment = await _service.GetByIdAsync(id, ct);
            if (assignment is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Work calendar exception shift {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(assignment));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.WorkCalendarExceptionShift.Add)]
        public async Task<ActionResult<ApiResponse<WorkCalendarExceptionShiftDto>>> Create(WorkCalendarExceptionShiftRequest request, CancellationToken ct)
        {
            var result = await _service.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.WorkCalendarExceptionShift.Edit)]
        public async Task<ActionResult<ApiResponse<WorkCalendarExceptionShiftDto>>> Update(ulong id, WorkCalendarExceptionShiftRequest request, CancellationToken ct)
        {
            var result = await _service.UpdateAsync(id, request, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpDelete("{id:long}")]
        [RequirePermission(PermissionCodes.WorkCalendarExceptionShift.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Work calendar exception shift deleted."));
        }
    }
}
