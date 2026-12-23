using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Application.Modules.Disassembly.DTOs;
using RFactory.Application.Modules.Disassembly.Services;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Constants;
using RFactory.Shared.Exceptions;
using Xunit;

namespace RFactory.Tests;

public class DisassemblyModuleTests
{
    [Fact]
    public void PermissionCatalog_ContainsDisassemblyGroups()
    {
        foreach (var groupCode in new[] { "disassembly-bom", "disassembly-order", "disassembly-statistic" })
        {
            var grp = PermissionCatalog.Groups.FirstOrDefault(g => g.Code == groupCode);
            Assert.NotNull(grp);
            Assert.NotEmpty(grp!.Permissions);
        }

        Assert.Contains(PermissionCodes.DisassemblyBom.View, PermissionCatalog.AllCodes);
        Assert.Contains(PermissionCodes.DisassemblyOrder.Approve, PermissionCatalog.AllCodes);
        Assert.Contains(PermissionCodes.DisassemblyStatistic.Add, PermissionCatalog.AllCodes);
    }

    [Fact]
    public async Task DisassemblySettings_Toggle_RoundTrip()
    {
        using var scope = new TestScope();
        var svc = new SystemSettingService(scope.Context);

        Assert.False((await svc.GetDisassemblySettingsAsync()).EnableManagement);
        var updated = await svc.UpdateDisassemblySettingsAsync(new UpdateDisassemblySettingsRequest { EnableManagement = true }, "admin");
        Assert.True(updated.EnableManagement);
    }

    [Fact]
    public async Task DisassemblyBom_ReverseLookup_And_Clone_Works()
    {
        using var scope = new TestScope();
        await SeedMasterAsync(scope);

        var bomSvc = new DisassemblyBomService(scope.Context);
        var bom = await bomSvc.CreateAsync(new SaveDisassemblyBomRequest
        {
            BomName = "Tháo dỡ Cá hồi nguyên con",
            SourceProductId = 1,
            SourceUnitId = 1,
            BomType = 1, // FixedPercentage
            LossRatePercent = 10m,
            IsDefault = true,
            IsActive = true,
            Outputs = new List<SaveDisassemblyBomOutputRequest>
            {
                new() { RecoveredProductId = 2, UnitId = 1, OutputNature = 1, RecoveryRatePercent = 60m },
                new() { RecoveredProductId = 3, UnitId = 1, OutputNature = 2, RecoveryRatePercent = 40m },
            },
            Operations = new List<SaveDisassemblyBomOperationRequest>
            {
                new() { SequenceNo = 1, OperationCode = "CD01", OperationName = "Rã đông & Sơ chế", EstimatedMinutes = 30 },
                new() { SequenceNo = 2, OperationCode = "CD02", OperationName = "Phi lê tách phần", EstimatedMinutes = 60 },
            },
        }, "admin");

        Assert.Equal("BOMTD00001", bom.BomCode);
        Assert.Equal(0.9m, bom.AfterLossFactor);
        Assert.Equal(2, bom.Outputs.Count);
        Assert.Equal(2, bom.Operations.Count);

        var matches = await bomSvc.GetByRecoveredProductAsync(2);
        Assert.Single(matches);
        Assert.Equal(bom.Id, matches[0].Id);

        var cloned = await bomSvc.CloneAsync(bom.Id, "admin");
        Assert.Equal("BOMTD00002", cloned.BomCode);
        Assert.False(cloned.IsDefault);
    }

    [Fact]
    public async Task DisassemblyOrder_EndToEnd_DemandPrefill_Statistics_Progress_Warehouse_And_Qc()
    {
        using var scope = new TestScope();
        await SeedMasterAsync(scope);

        var bomSvc = new DisassemblyBomService(scope.Context);
        var bom = await bomSvc.CreateAsync(new SaveDisassemblyBomRequest
        {
            BomName = "BOM Tháo cá hồi (50% Fillet)",
            SourceProductId = 1,
            SourceUnitId = 1,
            BomType = 1,
            LossRatePercent = 0m,
            EstimatedDurationMinutes = 120,
            IsDefault = true,
            IsActive = true,
            Outputs = new List<SaveDisassemblyBomOutputRequest>
            {
                new() { RecoveredProductId = 2, UnitId = 1, OutputNature = 1, RecoveryRatePercent = 50m },
                new() { RecoveredProductId = 3, UnitId = 1, OutputNature = 2, RecoveryRatePercent = 50m },
            },
            Operations = new List<SaveDisassemblyBomOperationRequest>
            {
                new() { SequenceNo = 1, OperationCode = "CD01", OperationName = "Cắt tách", EstimatedMinutes = 60 },
            },
        }, "admin");

        var orderSvc = new DisassemblyOrderService(scope.Context, bomSvc);
        var demands = await orderSvc.GetSourceDemandsAsync("SALES_ORDER", new List<ulong> { 500 });
        Assert.Single(demands);
        Assert.Equal(50m, demands[0].DemandQty);
        Assert.Single(demands[0].CandidateBoms);

        // Request 50kg Fillet (50% recovery) => needs 100kg whole salmon
        var draft = await orderSvc.ComputeOrderFromDemandsAsync("SALES_ORDER", new List<ComputeOrderFromDemandLineRequest>
        {
            new()
            {
                SourceDocType = "SALES_ORDER",
                SourceDocId = 500,
                SourceDocNo = "DH0001",
                RecoveredProductId = 2,
                RequestedRecoveredQty = 50m,
                DisassemblyBomId = bom.Id,
            },
        });
        Assert.Single(draft.SourceItems);
        Assert.Equal(100m, draft.SourceItems[0].SourceQty);

        draft.FactoryId = 1;
        var order = await orderSvc.CreateAsync(draft, "admin");
        Assert.Equal("LTD00001", order.OrderNo);
        Assert.Equal(2, order.RecoveredItems.Count);
        Assert.Equal(50m, order.RecoveredItems[0].PlannedQty);
        Assert.Single(order.Operations);

        // Goods Issue for source item
        var gi = await orderSvc.CreateGoodsIssueAsync(order.Id, new CreateDisassemblyWarehouseDocRequest { WarehouseId = 5 }, "admin");
        Assert.StartsWith("YCX-LTD00001", gi.DocumentNo);
        Assert.Equal(100m, gi.TotalQuantity);

        // Statistic Ticket recording 60kg dismantled and 30kg fillet + 30kg bones
        var statSvc = new DisassemblyStatisticService(scope.Context);
        var reloadedOrder = await orderSvc.GetByIdAsync(order.Id);
        var ticket = await statSvc.CreateAsync(new SaveDisassemblyStatisticTicketRequest
        {
            DisassemblyOrderId = order.Id,
            TrackByOperator = true,
            TrackByMachine = true,
            StartTime = new DateTime(2026, 8, 10, 8, 0, 0),
            EndTime = new DateTime(2026, 8, 10, 10, 0, 0),
            DowntimeMinutes = 15,
            Lines = new List<SaveDisassemblyStatisticLineRequest>
            {
                new() { LineType = 1, SourceItemId = reloadedOrder!.SourceItems[0].Id, ProductId = 1, UnitId = 1, Quantity = 60m, PassedQty = 60m, EmployeeId = 30, MachineId = 10 },
                new() { LineType = 2, RecoveredItemId = reloadedOrder.RecoveredItems[0].Id, ProductId = 2, UnitId = 1, Quantity = 30m, PassedQty = 28m, EmployeeId = 30, MachineId = 10 },
                new() { LineType = 2, RecoveredItemId = reloadedOrder.RecoveredItems[1].Id, ProductId = 3, UnitId = 1, Quantity = 30m, PassedQty = 30m, EmployeeId = 30, MachineId = 10 },
            },
        }, "admin");

        Assert.Equal("TKTD00001", ticket.TicketNo);
        Assert.Equal(105, ticket.ActualDurationMinutes);

        var afterStat = await orderSvc.GetByIdAsync(order.Id);
        Assert.Equal(60m, afterStat!.DisassemblyProgressPercent);
        Assert.Equal(60m, afterStat.RecoveryProgressPercent); // (30+30)/(50+50) = 60%

        // Completing order with incomplete operation triggers Ask guard unless CompleteAll/KeepAsIs passed
        await Assert.ThrowsAsync<BusinessException>(() =>
            orderSvc.ChangeStatusAsync(order.Id, new ChangeDisassemblyStatusRequest { Status = 3, OperationCompletionMode = "Ask" }, "admin"));

        var completed = await orderSvc.ChangeStatusAsync(order.Id, new ChangeDisassemblyStatusRequest { Status = 3, OperationCompletionMode = "CompleteAll" }, "admin");
        Assert.Equal(3, completed.Status);
        Assert.Equal(3, completed.Operations[0].Status);

        // QC Request & Goods Receipt
        var qc = await orderSvc.CreateQcRequestAsync(order.Id, "admin");
        Assert.StartsWith("YCKT-TD-", qc.DocumentNo);

        var gr = await orderSvc.CreateGoodsReceiptAsync(order.Id, new CreateDisassemblyWarehouseDocRequest { WarehouseId = 5 }, "admin");
        Assert.StartsWith("PNK-TD-LTD00001", gr.DocumentNo);
        Assert.Equal(60m, gr.TotalQuantity);
    }

    [Fact]
    public async Task DisassemblyBom_AutoOperationCodes_And_SoftDeleteCodeReuse_And_JointCoProducts()
    {
        using var scope = new TestScope();
        await SeedMasterAsync(scope);
        var bomSvc = new DisassemblyBomService(scope.Context);

        // Operations with explicit SequenceNo and empty OperationCode should get distinct CD01, CD02
        var bom = await bomSvc.CreateAsync(new SaveDisassemblyBomRequest
        {
            BomCode = "BOMTD-EDGE-1",
            BomName = "BOM Đồng sản phẩm",
            SourceProductId = 1,
            SourceUnitId = 1,
            BomType = 1,
            LossRatePercent = 0m,
            IsDefault = true,
            IsActive = true,
            Outputs = new List<SaveDisassemblyBomOutputRequest>
            {
                new() { RecoveredProductId = 2, UnitId = 1, OutputNature = 1, RecoveryRatePercent = 50m },
                new() { RecoveredProductId = 3, UnitId = 1, OutputNature = 2, RecoveryRatePercent = 50m },
            },
            Operations = new List<SaveDisassemblyBomOperationRequest>
            {
                new() { SequenceNo = 1, OperationCode = "", OperationName = "Bước 1", EstimatedMinutes = 10 },
                new() { SequenceNo = 2, OperationCode = "", OperationName = "Bước 2", EstimatedMinutes = 20 },
            },
        }, "admin");

        Assert.Equal("CD01", bom.Operations[0].OperationCode);
        Assert.Equal("CD02", bom.Operations[1].OperationCode);

        // Joint co-product demand: 50kg Fillet (needs 100kg Salmon) + 40kg Bones (needs 80kg Salmon)
        // from SAME BOM => takes Max(100, 80) = 100kg Salmon, NOT 180kg!
        var orderSvc = new DisassemblyOrderService(scope.Context, bomSvc);
        var draft = await orderSvc.ComputeOrderFromDemandsAsync("SALES_ORDER", new List<ComputeOrderFromDemandLineRequest>
        {
            new() { SourceDocType = "SALES_ORDER", SourceDocId = 500, SourceDocNo = "DH0001", RecoveredProductId = 2, RequestedRecoveredQty = 50m, DisassemblyBomId = bom.Id },
            new() { SourceDocType = "SALES_ORDER", SourceDocId = 500, SourceDocNo = "DH0001", RecoveredProductId = 3, RequestedRecoveredQty = 40m, DisassemblyBomId = bom.Id },
        });
        Assert.Single(draft.SourceItems);
        Assert.Equal(100m, draft.SourceItems[0].SourceQty);

        // Soft-delete BOM and attempt creating same BomCode -> throws BusinessException
        var disposable = await bomSvc.CreateAsync(new SaveDisassemblyBomRequest
        {
            BomCode = "BOMTD-DEL-1",
            BomName = "BOM Sẽ xóa",
            SourceProductId = 1,
            SourceUnitId = 1,
            BomType = 2,
            IsActive = true,
            Outputs = new List<SaveDisassemblyBomOutputRequest>
            {
                new() { RecoveredProductId = 2, UnitId = 1, OutputNature = 1, FixedQuantity = 2m },
            },
        }, "admin");
        Assert.True(await bomSvc.DeleteAsync(disposable.Id));

        await Assert.ThrowsAsync<BusinessException>(() => bomSvc.CreateAsync(new SaveDisassemblyBomRequest
        {
            BomCode = "BOMTD-DEL-1",
            BomName = "BOM Trùng mã đã xóa",
            SourceProductId = 1,
            SourceUnitId = 1,
            BomType = 2,
            IsActive = true,
            Outputs = new List<SaveDisassemblyBomOutputRequest>
            {
                new() { RecoveredProductId = 2, UnitId = 1, OutputNature = 1, FixedQuantity = 2m },
            },
        }, "admin"));
    }

    [Fact]
    public async Task DisassemblyStatistic_Validation_QcGate_MultiProductQc_And_DeleteRevertsOrderStatus()
    {
        using var scope = new TestScope();
        await SeedMasterAsync(scope);

        var settingSvc = new SystemSettingService(scope.Context);
        await settingSvc.UpdateQcWarehouseSettingsAsync(new UpdateQcWarehouseSettingsRequest
        {
            RequireBeforeWarehouseReceipt = true,
        }, "admin");

        var bomSvc = new DisassemblyBomService(scope.Context);
        var bom = await bomSvc.CreateAsync(new SaveDisassemblyBomRequest
        {
            BomName = "BOM QC Gate",
            SourceProductId = 1,
            SourceUnitId = 1,
            BomType = 1,
            LossRatePercent = 0m,
            IsDefault = true,
            IsActive = true,
            Outputs = new List<SaveDisassemblyBomOutputRequest>
            {
                new() { RecoveredProductId = 2, UnitId = 1, OutputNature = 1, RecoveryRatePercent = 50m },
                new() { RecoveredProductId = 3, UnitId = 1, OutputNature = 2, RecoveryRatePercent = 50m },
            },
        }, "admin");

        var orderSvc = new DisassemblyOrderService(scope.Context, bomSvc);
        var order = await orderSvc.CreateAsync(new SaveDisassemblyOrderRequest
        {
            OrderNo = "LTD-EDGE-1",
            SourceType = "MANUAL",
            SourceItems = new List<SaveDisassemblyOrderSourceItemRequest>
            {
                new() { SourceProductId = 1, UnitId = 1, SourceQty = 100m, DisassemblyBomId = bom.Id },
            },
        }, "admin");

        // Goods Issue marks IssuedQty = 100 -> updating order metadata preserves IssuedQty
        var gi1 = await orderSvc.CreateGoodsIssueAsync(order.Id, new CreateDisassemblyWarehouseDocRequest { WarehouseId = 5 }, "admin");
        Assert.EndsWith("-01", gi1.DocumentNo);

        var updatedMeta = await orderSvc.UpdateAsync(order.Id, new SaveDisassemblyOrderRequest
        {
            OrderNo = order.OrderNo,
            SourceType = "MANUAL",
            Description = "Cập nhật diễn giải sau khi xuất",
            SourceItems = new List<SaveDisassemblyOrderSourceItemRequest>
            {
                new() { SourceProductId = 1, UnitId = 1, SourceQty = 50m, DisassemblyBomId = bom.Id },
            },
        }, "admin");
        Assert.Equal(100m, updatedMeta.SourceItems[0].IssuedQty);
        Assert.Equal(100m, updatedMeta.SourceItems[0].SourceQty);

        var statSvc = new DisassemblyStatisticService(scope.Context);
        var srcId = updatedMeta.SourceItems[0].Id;
        var rec1Id = updatedMeta.RecoveredItems[0].Id;
        var rec2Id = updatedMeta.RecoveredItems[1].Id;

        // Invalid EndTime < StartTime rejected
        await Assert.ThrowsAsync<BusinessException>(() => statSvc.CreateAsync(new SaveDisassemblyStatisticTicketRequest
        {
            DisassemblyOrderId = order.Id,
            StartTime = new DateTime(2026, 8, 10, 10, 0, 0),
            EndTime = new DateTime(2026, 8, 10, 9, 0, 0),
            Lines = new List<SaveDisassemblyStatisticLineRequest>
            {
                new() { LineType = 1, SourceItemId = srcId, ProductId = 1, UnitId = 1, Quantity = 10m, PassedQty = 10m },
            },
        }, "admin"));

        // Invalid Downtime > elapsed rejected
        await Assert.ThrowsAsync<BusinessException>(() => statSvc.CreateAsync(new SaveDisassemblyStatisticTicketRequest
        {
            DisassemblyOrderId = order.Id,
            StartTime = new DateTime(2026, 8, 10, 8, 0, 0),
            EndTime = new DateTime(2026, 8, 10, 8, 30, 0),
            DowntimeMinutes = 45,
            Lines = new List<SaveDisassemblyStatisticLineRequest>
            {
                new() { LineType = 1, SourceItemId = srcId, ProductId = 1, UnitId = 1, Quantity = 10m, PassedQty = 10m },
            },
        }, "admin"));

        // Valid ticket completing full order (100kg source -> 50kg Fillet (45 passed), 50kg Bones (50 passed))
        var ticket = await statSvc.CreateAsync(new SaveDisassemblyStatisticTicketRequest
        {
            DisassemblyOrderId = order.Id,
            StartTime = new DateTime(2026, 8, 10, 8, 0, 0),
            EndTime = new DateTime(2026, 8, 10, 10, 0, 0),
            DowntimeMinutes = 10,
            Lines = new List<SaveDisassemblyStatisticLineRequest>
            {
                new() { LineType = 1, SourceItemId = srcId, ProductId = 1, UnitId = 1, Quantity = 100m, PassedQty = 100m },
                new() { LineType = 2, RecoveredItemId = rec1Id, ProductId = 2, UnitId = 1, Quantity = 50m, PassedQty = 45m },
                new() { LineType = 2, RecoveredItemId = rec2Id, ProductId = 3, UnitId = 1, Quantity = 50m, PassedQty = 50m },
            },
        }, "admin");

        var afterComplete = await orderSvc.GetByIdAsync(order.Id);
        Assert.Equal(3, afterComplete!.Status);

        // Multi-product QC request creates 2 requests (Fillet & Bones)
        var qc = await orderSvc.CreateQcRequestAsync(order.Id, "admin");
        Assert.Equal(2, qc.LineCount);
        Assert.Equal(100m, qc.TotalQuantity);

        // QC gate enabled => GoodsReceipt only receives PassedQty = 45 + 50 = 95 (not 100)
        var gr = await orderSvc.CreateGoodsReceiptAsync(order.Id, new CreateDisassemblyWarehouseDocRequest { WarehouseId = 5 }, "admin");
        Assert.Equal(95m, gr.TotalQuantity);

        // Deleting ticket recomputes status back from Completed to InProgress (because IssuedQty > 0)
        Assert.True(await statSvc.DeleteAsync(ticket.Id));
        var afterDelete = await orderSvc.GetByIdAsync(order.Id);
        Assert.Equal(2, afterDelete!.Status);
        Assert.Equal(0m, afterDelete.DisassemblyProgressPercent);
    }

    [Fact]
    public async Task DisassemblyOrder_MasterPlanAndMoDemands_FixedQtyBom_ExcelWorkbook_And_IncrementalReceipts()
    {
        using var scope = new TestScope();
        await SeedMasterAsync(scope);

        // Seed Master Production Plan & Production Order requiring recovered items
        scope.Context.MasterProductionPlans.Add(new MasterProductionPlan
        {
            Id = 700,
            PlanCode = "KHSX-01",
            PlanName = "Kế hoạch T8",
            FromDate = new DateTime(2026, 8, 1),
            ToDate = new DateTime(2026, 8, 20),
            Status = 2,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });
        scope.Context.MasterProductionPlanItems.Add(new MasterProductionPlanItem
        {
            Id = 701,
            MasterPlanId = 700,
            ProductId = 2,
            ProductCode = "FILLET",
            ProductName = "Phi lê cá hồi",
            UnitId = 1,
            UnitName = "kg",
            PlannedQuantity = 20m,
            RemainingQuantity = 10m,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });
        scope.Context.ProductionOrders.Add(new ProductionOrder
        {
            Id = 800,
            OrderNo = "LSX-TD-01",
            ProductId = 2,
            UnitId = 1,
            PlannedQuantity = 10m,
            PlannedEndDate = new DateTime(2026, 8, 22),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });
        scope.Context.ProductionOrderMaterials.Add(new ProductionOrderMaterial
        {
            Id = 801,
            ProductionOrderId = 800,
            ProductId = 3,
            ProductCode = "XUONG",
            ProductName = "Đầu xương cá hồi",
            UnitId = 1,
            UnitName = "kg",
            RequiredQuantity = 8m,
            IssuedQuantity = 0m,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });
        await scope.Context.SaveChangesAsync();

        var bomSvc = new DisassemblyBomService(scope.Context);
        var fixedBom = await bomSvc.CreateAsync(new SaveDisassemblyBomRequest
        {
            BomName = "BOM Số lượng cố định",
            SourceProductId = 1,
            SourceUnitId = 1,
            BomType = 2, // FixedQuantity: 1 source -> 2kg Fillet + 1kg Bones
            LossRatePercent = 0m,
            IsDefault = true,
            IsActive = true,
            Outputs = new List<SaveDisassemblyBomOutputRequest>
            {
                new() { RecoveredProductId = 2, UnitId = 1, OutputNature = 1, FixedQuantity = 2m },
                new() { RecoveredProductId = 3, UnitId = 1, OutputNature = 2, FixedQuantity = 1m },
            },
        }, "admin");

        var orderSvc = new DisassemblyOrderService(scope.Context, bomSvc);
        var mppDemands = await orderSvc.GetSourceDemandsAsync("MASTER_PLAN", new List<ulong> { 700 });
        Assert.Single(mppDemands);
        Assert.Equal(10m, mppDemands[0].DemandQty);

        var moDemands = await orderSvc.GetSourceDemandsAsync("PRODUCTION_ORDER", new List<ulong> { 800 });
        Assert.Single(moDemands);
        Assert.Equal(8m, moDemands[0].DemandQty);

        // All zero requested qty throws BusinessException
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.ComputeOrderFromDemandsAsync("MASTER_PLAN", new List<ComputeOrderFromDemandLineRequest>
        {
            new() { SourceDocType = "MASTER_PLAN", SourceDocId = 700, SourceDocNo = "KHSX-01", RecoveredProductId = 2, RequestedRecoveredQty = 0m, DisassemblyBomId = fixedBom.Id },
        }));

        // FixedQty reverse calc: 10kg Fillet / 2 = 5kg source
        var draft = await orderSvc.ComputeOrderFromDemandsAsync("MASTER_PLAN", new List<ComputeOrderFromDemandLineRequest>
        {
            new() { SourceDocType = "MASTER_PLAN", SourceDocId = 700, SourceDocNo = "KHSX-01", RecoveredProductId = 2, RequestedRecoveredQty = 10m, DisassemblyBomId = fixedBom.Id },
        });
        Assert.Equal(5m, draft.SourceItems[0].SourceQty);

        var order = await orderSvc.CreateAsync(draft, "admin");
        var srcId = order.SourceItems[0].Id;
        var recFillet = order.RecoveredItems[0].Id;
        var recBones = order.RecoveredItems[1].Id;

        // Batch 1 statistic: 6kg Fillet + 3kg Bones -> receipt #1 receives 9kg
        var statSvc = new DisassemblyStatisticService(scope.Context);
        var t1 = await statSvc.CreateAsync(new SaveDisassemblyStatisticTicketRequest
        {
            DisassemblyOrderId = order.Id,
            StartTime = new DateTime(2026, 8, 12, 8, 0, 0),
            EndTime = new DateTime(2026, 8, 12, 9, 0, 0),
            Lines = new List<SaveDisassemblyStatisticLineRequest>
            {
                new() { LineType = 1, SourceItemId = srcId, ProductId = 1, UnitId = 1, Quantity = 3m, PassedQty = 3m },
                new() { LineType = 2, RecoveredItemId = recFillet, ProductId = 2, UnitId = 1, Quantity = 6m, PassedQty = 6m },
                new() { LineType = 2, RecoveredItemId = recBones, ProductId = 3, UnitId = 1, Quantity = 3m, PassedQty = 3m },
            },
        }, "admin");

        var gr1 = await orderSvc.CreateGoodsReceiptAsync(order.Id, new CreateDisassemblyWarehouseDocRequest { WarehouseId = 5 }, "admin");
        Assert.Equal(9m, gr1.TotalQuantity);
        Assert.EndsWith("-01", gr1.DocumentNo);

        // Batch 2 statistic: remaining 4kg Fillet + 2kg Bones -> receipt #2 receives ONLY remaining 6kg
        await statSvc.CreateAsync(new SaveDisassemblyStatisticTicketRequest
        {
            DisassemblyOrderId = order.Id,
            StartTime = new DateTime(2026, 8, 12, 10, 0, 0),
            EndTime = new DateTime(2026, 8, 12, 11, 0, 0),
            Lines = new List<SaveDisassemblyStatisticLineRequest>
            {
                new() { LineType = 1, SourceItemId = srcId, ProductId = 1, UnitId = 1, Quantity = 2m, PassedQty = 2m },
                new() { LineType = 2, RecoveredItemId = recFillet, ProductId = 2, UnitId = 1, Quantity = 4m, PassedQty = 4m },
                new() { LineType = 2, RecoveredItemId = recBones, ProductId = 3, UnitId = 1, Quantity = 2m, PassedQty = 2m },
            },
        }, "admin");

        var gr2 = await orderSvc.CreateGoodsReceiptAsync(order.Id, new CreateDisassemblyWarehouseDocRequest { WarehouseId = 5 }, "admin");
        Assert.Equal(6m, gr2.TotalQuantity);
        Assert.EndsWith("-02", gr2.DocumentNo);

        // Deleting order with active statistic ticket is blocked
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.DeleteAsync(order.Id));

        // Verify valid Excel workbooks for all 3 Disassembly exports
        using (var wbBom = new XLWorkbook(new MemoryStream(await bomSvc.ExportExcelAsync())))
            Assert.True(wbBom.Worksheets.Contains("Định mức tháo dỡ"));
        using (var wbOrd = new XLWorkbook(new MemoryStream(await orderSvc.ExportExcelAsync())))
            Assert.True(wbOrd.Worksheets.Contains("Thành phẩm thu hồi"));
        using (var wbStat = new XLWorkbook(new MemoryStream(await statSvc.ExportExcelAsync())))
            Assert.True(wbStat.Worksheets.Contains("Chi tiết thống kê"));

        // Cancelled disassembly order blocks warehouse, QC, and statistic operations
        var cancelOrder = await orderSvc.CreateAsync(new SaveDisassemblyOrderRequest
        {
            SourceType = "MANUAL",
            SourceItems = new List<SaveDisassemblyOrderSourceItemRequest>
            {
                new() { SourceProductId = 1, UnitId = 1, SourceQty = 5m, DisassemblyBomId = fixedBom.Id },
            },
        }, "admin");
        await orderSvc.ChangeStatusAsync(cancelOrder.Id, new ChangeDisassemblyStatusRequest { Status = 5 }, "admin");

        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.CreateGoodsIssueAsync(cancelOrder.Id, new CreateDisassemblyWarehouseDocRequest { WarehouseId = 5 }, "admin"));
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.CreateQcRequestAsync(cancelOrder.Id, "admin"));
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.CreateGoodsReceiptAsync(cancelOrder.Id, new CreateDisassemblyWarehouseDocRequest { WarehouseId = 5 }, "admin"));
        await Assert.ThrowsAsync<BusinessException>(() => statSvc.CreateAsync(new SaveDisassemblyStatisticTicketRequest
        {
            DisassemblyOrderId = cancelOrder.Id,
            StartTime = new DateTime(2026, 8, 12, 8, 0, 0),
            EndTime = new DateTime(2026, 8, 12, 9, 0, 0),
            Lines = new List<SaveDisassemblyStatisticLineRequest>
            {
                new() { LineType = 1, ProductId = 1, UnitId = 1, Quantity = 1m, PassedQty = 1m },
            },
        }, "admin"));
    }

    private static async Task SeedMasterAsync(TestScope scope)
    {
        scope.Context.Factories.Add(new Factory { Id = 1, FactoryCode = "NM01", FactoryName = "Nhà máy Chính", CreatedDate = DateTime.UtcNow, CreatedBy = "seed" });
        scope.Context.Units.Add(new Unit { Id = 1, UnitCode = "KG", UnitName = "kg", IsActive = true, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" });
        scope.Context.Products.AddRange(
            new Product { Id = 1, ProductCode = "CAHOI", ProductName = "Cá hồi nguyên con", DefaultUnitId = 1, Status = 1, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" },
            new Product { Id = 2, ProductCode = "FILLET", ProductName = "Phi lê cá hồi", DefaultUnitId = 1, Status = 1, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" },
            new Product { Id = 3, ProductCode = "XUONG", ProductName = "Đầu xương cá hồi", DefaultUnitId = 1, Status = 1, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" }
        );
        scope.Context.Employees.Add(new Employee { Id = 30, EmployeeCode = "NV01", FullName = "Trần Văn B", Status = 1, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" });
        scope.Context.Machines.Add(new Machine { Id = 10, MachineCode = "MC01", MachineName = "Máy cắt số 1", CreatedDate = DateTime.UtcNow, CreatedBy = "seed" });
        scope.Context.Warehouses.Add(new Warehouse { Id = 5, WarehouseCode = "KHO1", WarehouseName = "Kho lạnh", IsActive = true, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" });
        scope.Context.SalesOrders.Add(new SalesOrder { Id = 500, OrderNo = "DH0001", CustomerId = 1, OrderDate = DateTime.UtcNow, ExpectedDeliveryDate = DateTime.UtcNow.AddDays(5), Status = 2, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" });
        scope.Context.SalesOrderItems.Add(new SalesOrderItem { Id = 501, SalesOrderId = 500, ProductId = 2, UnitId = 1, OrderedQuantity = 50m, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" });
        await scope.Context.SaveChangesAsync();
    }
}
