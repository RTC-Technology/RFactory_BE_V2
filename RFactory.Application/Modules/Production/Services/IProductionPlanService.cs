using RFactory.Application.Modules.Production.DTOs;
using RFactory.Infrastructure.Entities;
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


    public interface IProductionPlanCalculationService
    {
        Task<List<ProductionPlanCalculationDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionPlanCalculationDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionPlanCalculationDto>> CreateAsync(ProductionPlanCalculationRequest request, CancellationToken ct = default);
        Task<Result<ProductionPlanCalculationDto>> UpdateAsync(ulong id, ProductionPlanCalculationRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);

        Task<Result> CompleteCalculationAsync(ProductionPlanCalculation calculation, CancellationToken ct = default);
        Task<Result> FailCalculationAsync(ProductionPlanCalculation calculation, string errorMessage, CancellationToken ct = default);
        Task<Result> SupersedeCalculationAsync(ProductionPlanCalculation calculation, string errorMessage, CancellationToken ct = default);
        Task<Result<ProductionPlanCalculationDto>> CalculateAsync(ProductionPlanCalculationRequest cal, CancellationToken ct = default);
        Task<Result<List<ProductionPlanCalculationDto>>> CalculateBatchAsync(List<ProductionPlanCalculationRequest> cals, CancellationToken ct = default);
    }

    public interface IProductionPlanFgBalanceService
    {
        Task<List<ProductionPlanFgBalanceDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionPlanFgBalanceDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionPlanFgBalanceDto>> CreateAsync(ProductionPlanFgBalanceRequest request, CancellationToken ct = default);
        Task<Result<ProductionPlanFgBalanceDto>> UpdateAsync(ulong id, ProductionPlanFgBalanceRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);

        Task<Result<List<ProductionPlanInventoryBalanceDto>>> GetFinishedGoodsBalanceAsync(ulong factoryId, List<ulong> productIds, CancellationToken ct = default);
        Task<Result> CalculateAsync(ProductionPlan plan, ulong calculationId, List<ProductionPlanDetail> details, CancellationToken ct = default);
        Task<Result> CalculateBatchAsync(List<ProductionPlanCalculationItem> calItems, List<ProductionPlanInventoryBalanceDto> inventoryBalances, CancellationToken ct = default);
    }

    public interface IProductionPlanMaterialService
    {
        Task<List<ProductionPlanMaterialDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionPlanMaterialDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionPlanMaterialDto>> CreateAsync(ProductionPlanMaterialRequest request, CancellationToken ct = default);
        Task<Result<ProductionPlanMaterialDto>> UpdateAsync(ulong id, ProductionPlanMaterialRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);

        Task<Result<ProductionPlanMaterialCalculationContext>> CalculateBatchAsync(List<ProductionPlanCalculationItem> items, ulong calculationGroupId,
            ulong factoryId, CancellationToken ct = default);

        Task<Result<bool>> AggregateBatchAsync(ProductionPlanMaterialCalculationContext context, CancellationToken ct = default);
    }

    public interface IProductionPlanMaterialBalanceService
    {
        Task<List<ProductionPlanMaterialBalanceDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionPlanMaterialBalanceDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionPlanMaterialBalanceDto>> CreateAsync(ProductionPlanMaterialBalanceRequest request, CancellationToken ct = default);
        Task<Result<ProductionPlanMaterialBalanceDto>> UpdateAsync(ulong id, ProductionPlanMaterialBalanceRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);

        Task<Result<bool>> AllocateBatchAsync(ProductionPlanMaterialCalculationContext context, CancellationToken ct = default);
    }

    public interface IProductionPlanMaterialSourceService
    {
        Task<List<ProductionPlanMaterialSourceDto>> GetAllAsync(CancellationToken ct = default);
        Task<ProductionPlanMaterialSourceDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<ProductionPlanMaterialSourceDto>> CreateAsync(ProductionPlanMaterialSourceRequest request, CancellationToken ct = default);
        Task<Result<ProductionPlanMaterialSourceDto>> UpdateAsync(ulong id, ProductionPlanMaterialSourceRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }

    public interface IProductionPlanBomService
    {
        Task<Result<Dictionary<ulong, BomDefinitionDto>>> LoadBomGraphAsync(List<ulong> rootProductIds, CancellationToken ct = default);

        Task<Result<List<BomExplosionNode>>> ExplodeAsync(ulong productId, decimal requiredQty, Dictionary<ulong, BomDefinitionDto> bomGraph,
            Func<BomExplosionNode, CancellationToken, Task<decimal>> getQtyToExplode,
            CancellationToken ct = default);
    }

    //public interface IProductionPlanMaterialInventoryService
    //{
    //    Task<Result<List<ProductionPlanMaterialInventoryDto>>> GetMaterialBalanceAsync(ulong factoryId, List<ulong> productIds, CancellationToken ct = default);
    //}
}
