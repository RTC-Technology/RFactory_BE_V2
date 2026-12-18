using RFactory.Application.Modules.Production.DTOs;
using RFactory.Shared.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.Production.Services
{
    public interface IProductionTaskService
    {
        Task<List<ProductionTaskDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionTaskDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionTaskDto>> CreateAsync(ProductionTaskRequest request, CancellationToken ct = default);
        Task<Result<ProductionTaskDto>> UpdateAsync(ulong id, ProductionTaskRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }

    public interface IProductionTaskAssignmentService
    {
        Task<List<ProductionTaskAssignmentDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionTaskAssignmentDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionTaskAssignmentDto>> CreateAsync(ProductionTaskAssignmentRequest request, CancellationToken ct = default);
        Task<Result<ProductionTaskAssignmentDto>> UpdateAsync(ulong id, ProductionTaskAssignmentRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }

    public interface IProductionTaskExecutionService
    {
        Task<List<ProductionTaskExecutionDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionTaskExecutionDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionTaskExecutionDto>> CreateAsync(ProductionTaskExecutionRequest request, CancellationToken ct = default);
        Task<Result<List<ProductionTaskExecutionDto>>> CreateRangeAsync(List<ProductionTaskExecutionRequest> requests, CancellationToken ct = default);
        Task<Result<ProductionTaskExecutionDto>> UpdateAsync(ulong id, ProductionTaskExecutionRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }

    public interface IProductionTaskResultService
    {
        Task<List<ProductionTaskResultDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionTaskResultDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionTaskResultDto>> CreateAsync(ProductionTaskResultRequest request, CancellationToken ct = default);
        Task<Result<List<ProductionTaskResultDto>>> CreateRangeAsync(List<ProductionTaskResultRequest> requests, CancellationToken ct = default);
        Task<Result<ProductionTaskResultDto>> UpdateAsync(ulong id, ProductionTaskResultRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }
}
