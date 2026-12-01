using RFactory.Application.Modules.Production.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.Production.Services
{
    public class ProductionPlanMaterialCalculationContext
    {
        public ulong CalculationGroupId { get; set; }

        public ulong FactoryId { get; set; }

        // Toàn bộ dòng Source đã bung từ các Plan Detail.
        public List<ProductionPlanMaterialSourceDraft> Sources { get; set; } = new();

        // Snapshot tồn kho theo ProductId + WarehouseId.
        public List<ProductionPlanInventoryBalanceDto> Inventory { get; set; } = new();

        // Kết quả phân bổ theo ProductId + UnitId + WarehouseId.
        public List<ProductionPlanMaterialAllocationDto> Allocations { get; set; } = new();

        public List<Entities.ProductionPlanMaterial> Materials { get; set; } = new();
    }
}
