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
    [Route("api/master-data/work-calendar/assignments")]
    [ApiController]
    [Authorize]

    public class WorkCalendarAssignmentController : ControllerBase
    {
        private readonly IWorkCalendarAssignmentService _service;

        public WorkCalendarAssignmentController(IWorkCalendarAssignmentService service)
        {
            _service = service;
        }

        [HttpGet]
        [RequirePermission(PermissionCodes.WorkCalendarAssignment.View)]
        public async Task<ActionResult<ApiResponse<List<WorkCalendarAssignmentDto>>>> GetAll(CancellationToken ct)
        {
            var assignments = await _service.GetAllAsync(ct);
            return Ok(ApiResponseFactory.Success(assignments));
        }

        [HttpGet("{id:long}")]
        [RequirePermission(PermissionCodes.WorkCalendarAssignment.View)]
        public async Task<ActionResult<ApiResponse<WorkCalendarAssignmentDto>>> GetById(ulong id, CancellationToken ct)
        {
            var assignment = await _service.GetByIdAsync(id, ct);
            if (assignment is null)
            {
                return NotFound(ApiResponseFactory.Fail($"Work calendar assignment {id} was not found.", System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(assignment));
        }

        [HttpPost]
        [RequirePermission(PermissionCodes.WorkCalendarAssignment.Add)]
        public async Task<ActionResult<ApiResponse<WorkCalendarAssignmentDto>>> Create(WorkCalendarAssignmentRequest request, CancellationToken ct)
        {
            var result = await _service.CreateAsync(request, ct);
            if (!result.Succeeded)
            {
                return BadRequest(ApiResponseFactory.Fail(result.Error!));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpPut("{id:long}")]
        [RequirePermission(PermissionCodes.WorkCalendarAssignment.Edit)]
        public async Task<ActionResult<ApiResponse<WorkCalendarAssignmentDto>>> Update(ulong id, WorkCalendarAssignmentRequest request, CancellationToken ct)
        {
            var result = await _service.UpdateAsync(id, request, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success(result.Data));
        }

        [HttpDelete("{id:long}")]
        [RequirePermission(PermissionCodes.WorkCalendarAssignment.Delete)]
        public async Task<ActionResult<ApiResponse<object?>>> Delete(ulong id, CancellationToken ct)
        {
            var result = await _service.DeleteAsync(id, ct);
            if (!result.Succeeded)
            {
                return NotFound(ApiResponseFactory.Fail(result.Error!, System.Net.HttpStatusCode.NotFound));
            }

            return Ok(ApiResponseFactory.Success<object?>(null, "Work calendar assignment deleted."));
        }
    }
}
