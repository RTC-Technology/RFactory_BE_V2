using RFactory.Application.Modules.Production.DTOs;
using RFactory.Shared.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.Production.Services
{
    public interface IProductionPlanService
    {
        Task<List<ProductionPlanDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionPlanDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionPlanDto>> CreateAsync(ProductionPlanRequest request, CancellationToken ct = default);
        Task<Result<ProductionPlanDto>> UpdateAsync(ulong id, ProductionPlanRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }

    public interface IProductionPlanDetailService
    {
        Task<List<ProductionPlanDetailDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionPlanDetailDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionPlanDetailDto>> CreateAsync(ProductionPlanDetailRequest request, CancellationToken ct = default);
        Task<Result<ProductionPlanDetailDto>> UpdateAsync(ulong id, ProductionPlanDetailRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }

    public interface IProductionPlanDemandService
    {
        Task<List<ProductionPlanDemandDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionPlanDemandDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionPlanDemandDto>> CreateAsync(ProductionPlanDemandRequest request, CancellationToken ct = default);
        Task<Result<ProductionPlanDemandDto>> UpdateAsync(ulong id, ProductionPlanDemandRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }
}
