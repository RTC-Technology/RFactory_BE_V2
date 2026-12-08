using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RFactory.Application.Modules.Quality.DTOs;

namespace RFactory.Application.Modules.Quality.Services;

public interface IQualityInspectionRequestService
{
    Task<List<QualityInspectionRequestDto>> GetAllAsync(QualityInspectionRequestFilterDto? filter = null, CancellationToken ct = default);
    Task<QualityInspectionRequestStatusCountsDto> GetStatusCountsAsync(QualityInspectionRequestFilterDto? filter = null, CancellationToken ct = default);
    Task<QualityInspectionRequestDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
    Task<string> GetNextRequestNoAsync(CancellationToken ct = default);
    Task<QualityInspectionRequestDto> CreateAsync(QualityInspectionRequestSaveRequest request, string currentUser, CancellationToken ct = default);
    Task<QualityInspectionRequestDto> UpdateAsync(ulong id, QualityInspectionRequestSaveRequest request, string currentUser, CancellationToken ct = default);
    Task<bool> DeleteAsync(ulong id, CancellationToken ct = default);
    Task<QualityInspectionRequestDto> ChangeStatusAsync(ulong id, int status, string currentUser, CancellationToken ct = default);
    Task<CreateExecutionFromRequestResultDto> CreateExecutionAsync(ulong id, CreateExecutionFromInspectionRequestDto request, string currentUser, CancellationToken ct = default);
    Task<byte[]> ExportExcelAsync(QualityInspectionRequestFilterDto? filter = null, CancellationToken ct = default);
    Task<(byte[] Content, string RequestNo)> ExportDetailExcelAsync(ulong id, CancellationToken ct = default);
}
