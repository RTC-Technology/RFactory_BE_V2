using RFactory.Application.Modules.Production.DTOs;
using RFactory.Shared.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.Production.Services
{
    public interface IProductionScheduleService
    {
        Task<List<ProductionScheduleDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionScheduleDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionScheduleDto>> CreateAsync(ProductionScheduleRequest request, CancellationToken ct = default);
        Task<Result<ProductionScheduleDto>> UpdateAsync(ulong id, ProductionScheduleRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }
    public interface IProductionScheduleDetailService
    {
        Task<List<ProductionScheduleDetailDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionScheduleDetailDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionScheduleDetailDto>> CreateAsync(ProductionScheduleDetailRequest request, CancellationToken ct = default);
        Task<Result<ProductionScheduleDetailDto>> UpdateAsync(ulong id, ProductionScheduleDetailRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }
    public interface IProductionScheduleChangeLogService
    {
        Task<List<ProductionScheduleChangeLogDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionScheduleChangeLogDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionScheduleChangeLogDto>> CreateAsync(ProductionScheduleChangeLogRequest request, CancellationToken ct = default);
        Task<Result<ProductionScheduleChangeLogDto>> UpdateAsync(ulong id, ProductionScheduleChangeLogRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }
}
