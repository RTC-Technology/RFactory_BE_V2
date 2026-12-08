using RFactory.Application.Modules.MasterData.DTOs;
using RFactory.Shared.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.MasterData.Services
{
    public interface IWorkCalendarService
    {
        Task<List<WorkCalendarDto>> GetAllAsync(CancellationToken ct = default);
        Task<WorkCalendarDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<WorkCalendarDto>> CreateAsync(WorkCalendarRequest request, CancellationToken ct = default);
        Task<Result<WorkCalendarDto>> UpdateAsync(ulong id, WorkCalendarRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }

    public interface IWorkCalendarShiftService
    {
        Task<List<WorkCalendarShiftDto>> GetAllAsync(CancellationToken ct = default);
        Task<WorkCalendarShiftDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<WorkCalendarShiftDto>> CreateAsync(WorkCalendarShiftRequest request, CancellationToken ct = default);
        Task<Result<WorkCalendarShiftDto>> UpdateAsync(ulong id, WorkCalendarShiftRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }

    public interface IWorkCalendarExceptionService
    {
        Task<List<WorkCalendarExceptionDto>> GetAllAsync(CancellationToken ct = default);
        Task<WorkCalendarExceptionDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<WorkCalendarExceptionDto>> CreateAsync(WorkCalendarExceptionRequest request, CancellationToken ct = default);
        Task<Result<WorkCalendarExceptionDto>> UpdateAsync(ulong id, WorkCalendarExceptionRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }

    public interface IWorkCalendarExceptionShiftService
    {
        Task<List<WorkCalendarExceptionShiftDto>> GetAllAsync(CancellationToken ct = default);
        Task<WorkCalendarExceptionShiftDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<WorkCalendarExceptionShiftDto>> CreateAsync(WorkCalendarExceptionShiftRequest request, CancellationToken ct = default);
        Task<Result<WorkCalendarExceptionShiftDto>> UpdateAsync(ulong id, WorkCalendarExceptionShiftRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }

    public interface IWorkCalendarAssignmentService
    {
        Task<List<WorkCalendarAssignmentDto>> GetAllAsync(CancellationToken ct = default);
        Task<WorkCalendarAssignmentDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<WorkCalendarAssignmentDto>> CreateAsync(WorkCalendarAssignmentRequest request, CancellationToken ct = default);
        Task<Result<WorkCalendarAssignmentDto>> UpdateAsync(ulong id, WorkCalendarAssignmentRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }
}
