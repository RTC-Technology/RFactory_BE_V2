using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Application.Modules.GoodsReceipt.Services;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Exceptions;
using Xunit;

namespace RFactory.Tests;

/// <summary>
/// Guide #8 - Kiểm tra chất lượng trước khi nhập kho thành phẩm:
/// quy tắc gộp trạng thái KTCL của Lệnh sản xuất và cổng chặn Phiếu nhập kho thành phẩm.
/// </summary>
public class PreWarehouseQcGateTests
{
    private const int ProductionReceiptType = 2;

    private static InspectionExecution Execution(
        ulong id,
        int status,
        decimal inspectedQuantity,
        bool? approvedForWarehouse = null,
        ulong productionOrderId = 1,
        DateTime? completedAt = null)
        => new()
        {
            Id = id,
            CreatedBy = "seed",
            ExecutionNo = $"EXEC{id:000}",
            ProductionOrderId = productionOrderId,
            InspectionType = 1,
            Status = status,
            InspectedQuantity = inspectedQuantity,
            SampleSize = inspectedQuantity,
            ApprovedForWarehouse = approvedForWarehouse,
            CompletedAt = completedAt ?? DateTime.UtcNow,
        };

    private static async Task EnableQcGateAsync(TestScope scope, bool deduct = true, string rule = ProductionQcRules.AllApproved)
    {
        var keys = new Dictionary<string, string>
        {
            [QcWarehouseSettingKeys.RequireBeforeWarehouseReceipt] = "true",
            [QcWarehouseSettingKeys.ProductionStatusRule] = rule,
            [QcWarehouseSettingKeys.DeductInspectedQtyOnReceipt] = deduct ? "true" : "false",
        };

        foreach (var (key, value) in keys)
        {
            scope.Context.SystemSettings.Add(new SystemSetting
            {
                CreatedBy = "seed",
                SettingKey = key,
                SettingValue = value,
            });
        }

        await scope.Context.SaveChangesAsync();
    }

    private static async Task SeedProductionOrderAsync(TestScope scope, ulong orderId = 1, int? qcStatus = null)
    {
        scope.Context.ProductionOrders.Add(new ProductionOrder
        {
            Id = orderId,
            CreatedBy = "seed",
            OrderNo = $"LSX{orderId:00000}",
            ProductId = 1,
            UnitId = 1,
            PlannedQuantity = 1000m,
            Status = 3,
            QcStatus = qcStatus,
        });

        await scope.Context.SaveChangesAsync();
    }

    [Theory]
    [InlineData(ProductionQcRules.AllApproved, ProductionQcStatus.Approved)]
    [InlineData(ProductionQcRules.AnyApproved, ProductionQcStatus.Approved)]
    [InlineData(ProductionQcRules.LatestExecution, ProductionQcStatus.Approved)]
    public void ResolveStatus_AllApprovedExecutions_IsApproved(string rule, int expected)
    {
        var executions = new[]
        {
            Execution(1, 3, 100m, true, completedAt: new DateTime(2026, 1, 1)),
            Execution(2, 3, 50m, true, completedAt: new DateTime(2026, 1, 2)),
        };

        Assert.Equal(expected, ProductionQcStatus.ResolveStatus(rule, executions));
    }

    [Fact]
    public void ResolveStatus_AllApprovedRule_RejectsWhenAnyExecutionRejected()
    {
        var executions = new[]
        {
            Execution(1, 3, 100m, true, completedAt: new DateTime(2026, 1, 1)),
            Execution(2, 4, 20m, false, completedAt: new DateTime(2026, 1, 2)),
        };

        Assert.Equal(
            ProductionQcStatus.Rejected,
            ProductionQcStatus.ResolveStatus(ProductionQcRules.AllApproved, executions));
    }

    [Fact]
    public void ResolveStatus_AnyApprovedRule_ApprovesWhenOneExecutionApproved()
    {
        var executions = new[]
        {
            Execution(1, 3, 100m, true, completedAt: new DateTime(2026, 1, 1)),
            Execution(2, 4, 20m, false, completedAt: new DateTime(2026, 1, 2)),
        };

        Assert.Equal(
            ProductionQcStatus.Approved,
            ProductionQcStatus.ResolveStatus(ProductionQcRules.AnyApproved, executions));
    }

    [Fact]
    public void ResolveStatus_LatestExecutionRule_UsesNewestCompletedExecution()
    {
        var executions = new[]
        {
            Execution(1, 3, 100m, true, completedAt: new DateTime(2026, 1, 1)),
            Execution(2, 4, 20m, false, completedAt: new DateTime(2026, 1, 5)),
        };

        Assert.Equal(
            ProductionQcStatus.Rejected,
            ProductionQcStatus.ResolveStatus(ProductionQcRules.LatestExecution, executions));
    }

    [Fact]
    public void ResolveStatus_NoCompletedExecution_IsNotInspected()
    {
        var executions = new[]
        {
            Execution(1, 2, 100m),
        };

        Assert.Equal(ProductionQcStatus.NotInspected, ProductionQcStatus.ResolveStatus(ProductionQcRules.AllApproved, executions));
    }

    [Fact]
    public void SumApprovedQuantity_OnlyCountsCompletedAndApprovedExecutions()
    {
        var executions = new[]
        {
            Execution(1, 3, 100m, true),
            Execution(2, 3, 40m, false),
            Execution(3, 2, 10m, true),
            Execution(4, 5, 25m),
        };

        Assert.Equal(125m, ProductionQcStatus.SumApprovedQuantity(executions));
    }

    [Fact]
    public async Task ValidateProductionReceipt_WhenGateDisabled_AllowsWithoutQcTicket()
    {
        using var scope = new TestScope();
        await SeedProductionOrderAsync(scope);

        var gate = new QcWarehouseGateService(scope.Context);
        var result = await gate.ValidateProductionReceiptAsync(1, 500m);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task ValidateProductionReceipt_WhenOrderNotApproved_Blocks()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.NotInspected);

        var gate = new QcWarehouseGateService(scope.Context);
        var result = await gate.ValidateProductionReceiptAsync(1, 10m);

        Assert.False(result.Succeeded);
        Assert.Contains("chưa được đồng ý nhập kho", result.Error);
    }

    [Fact]
    public async Task ValidateProductionReceipt_WithoutProductionOrder_Blocks()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);

        var gate = new QcWarehouseGateService(scope.Context);
        var result = await gate.ValidateProductionReceiptAsync(null, 10m);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task ValidateProductionReceipt_QuantityOverApproved_Blocks()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);

        scope.Context.InspectionExecutions.Add(Execution(1, 3, 100m, true));
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);

        var ok = await gate.ValidateProductionReceiptAsync(1, 80m);
        Assert.True(ok.Succeeded);

        var tooMuch = await gate.ValidateProductionReceiptAsync(1, 120m);
        Assert.False(tooMuch.Succeeded);
        Assert.Contains("vượt quá số lượng được phép nhập kho", tooMuch.Error);
    }

    [Fact]
    public async Task ValidateProductionReceipt_DeductsPreviouslyReceivedQuantity()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);

        scope.Context.InspectionExecutions.Add(Execution(1, 3, 100m, true));
        scope.Context.GoodsReceipts.Add(new GoodsReceipt
        {
            Id = 1,
            CreatedBy = "seed",
            ReceiptNo = "PNK00001",
            ReceiptType = ProductionReceiptType,
            ReferenceId = 1,
            WarehouseId = 1,
            ReceiptDate = DateTime.UtcNow,
        });
        scope.Context.GoodsReceiptDetails.Add(new GoodsReceiptDetail
        {
            Id = 1,
            CreatedBy = "seed",
            GoodsReceiptId = 1,
            ProductId = 1,
            UnitId = 1,
            Quantity = 60m,
            ReceivedQty = 60m,
        });
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);

        var overRemaining = await gate.ValidateProductionReceiptAsync(1, 50m);
        Assert.False(overRemaining.Succeeded);

        var withinRemaining = await gate.ValidateProductionReceiptAsync(1, 40m);
        Assert.True(withinRemaining.Succeeded);

        // Khi sửa chính phiếu đã nhập 60 thì không cộng dồn chính nó -> còn 100.
        var selfEdit = await gate.ValidateProductionReceiptAsync(1, 100m, excludeReceiptId: 1);
        Assert.True(selfEdit.Succeeded);
    }

    [Fact]
    public async Task BuildPrefill_ReturnsProductAndRemainingQuantity()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);

        scope.Context.Products.Add(new Product
        {
            Id = 1,
            CreatedBy = "seed",
            ProductCode = "SP001",
            ProductName = "Thành phẩm A",
            DefaultUnitId = 1,
        });
        scope.Context.Units.Add(new Unit
        {
            Id = 1,
            CreatedBy = "seed",
            UnitCode = "PCS",
            UnitName = "Cái",
            IsActive = true,
        });
        scope.Context.InspectionExecutions.Add(Execution(7, 3, 120m, true));
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);
        var result = await gate.BuildPrefillAsync(7);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.True(result.Data!.CanCreateReceipt);
        Assert.Equal(1UL, result.Data.ProductionOrderId);
        Assert.Equal(120m, result.Data.Quantity);
        Assert.Equal(120m, result.Data.RemainingQuantity);
        Assert.Equal("SP001", result.Data.ProductCode);
        Assert.Equal(ProductionQcStatus.Approved, result.Data.QcStatus);
    }

    [Fact]
    public async Task BuildPrefill_WhenExecutionNotApproved_CannotCreateReceipt()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Rejected);

        scope.Context.InspectionExecutions.Add(Execution(8, 4, 30m, false));
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);
        var result = await gate.BuildPrefillAsync(8);

        Assert.True(result.Succeeded);
        Assert.False(result.Data!.CanCreateReceipt);
        Assert.False(result.Data.ApprovedForWarehouse);
        Assert.NotNull(result.Data.Message);
    }

    [Fact]
    public async Task BuildPrefill_UnknownExecution_Fails()
    {
        using var scope = new TestScope();

        var gate = new QcWarehouseGateService(scope.Context);
        var result = await gate.BuildPrefillAsync(999);

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task SyncProductionOrderQcStatus_WhenGateEnabled_WritesApprovedStatus()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope);

        scope.Context.InspectionExecutions.Add(Execution(1, 3, 100m, true));
        await scope.Context.SaveChangesAsync();

        await ProductionQcStatusSync.SyncAsync(scope.Context, 1, "tester");

        var order = await scope.Context.ProductionOrders.FindAsync(1UL);
        Assert.Equal(ProductionQcStatus.Approved, order!.QcStatus);
    }

    [Fact]
    public async Task SyncProductionOrderQcStatus_WhenGateDisabled_KeepsManualStatus()
    {
        using var scope = new TestScope();
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);

        scope.Context.InspectionExecutions.Add(Execution(1, 4, 100m, false));
        await scope.Context.SaveChangesAsync();

        await ProductionQcStatusSync.SyncAsync(scope.Context, 1, "tester");

        var order = await scope.Context.ProductionOrders.FindAsync(1UL);
        Assert.Equal(ProductionQcStatus.Approved, order!.QcStatus);
    }

    [Fact]
    public async Task ReadQcWarehouseSettings_DefaultsAreSafe()
    {
        using var scope = new TestScope();

        var settings = await SystemSettingService.ReadQcWarehouseSettingsAsync(scope.Context);

        Assert.False(settings.RequireBeforeWarehouseReceipt);
        Assert.Equal(ProductionQcRules.AllApproved, settings.ProductionStatusRule);
        Assert.False(settings.DeductInspectedQtyOnReceipt);
    }

    [Fact]
    public async Task UpdateQcWarehouseSettings_InvalidRule_Throws()
    {
        using var scope = new TestScope();
        var service = new SystemSettingService(scope.Context);

        await Assert.ThrowsAsync<BusinessException>(() => service.UpdateQcWarehouseSettingsAsync(
            new UpdateQcWarehouseSettingsRequest
            {
                RequireBeforeWarehouseReceipt = true,
                ProductionStatusRule = "NotARule",
            },
            "tester"));
    }

    [Fact]
    public async Task UpdateQcWarehouseSettings_PersistsAndFiltersUnknownQualities()
    {
        using var scope = new TestScope();
        var service = new SystemSettingService(scope.Context);

        var saved = await service.UpdateQcWarehouseSettingsAsync(
            new UpdateQcWarehouseSettingsRequest
            {
                RequireBeforeWarehouseReceipt = true,
                ProductionStatusRule = ProductionQcRules.AnyApproved,
                DeductInspectedQtyOnReceipt = true,
                AutoCreateReceipt = true,
                AutoCreateReceiptBy = new List<string> { "Passed", "Passed", "Bogus" },
            },
            "tester");

        Assert.True(saved.RequireBeforeWarehouseReceipt);
        Assert.Equal(ProductionQcRules.AnyApproved, saved.ProductionStatusRule);
        Assert.True(saved.DeductInspectedQtyOnReceipt);
        Assert.True(saved.AutoCreateReceipt);
        // "Bogus" is not a QC conclusion and the duplicate collapses to one entry.
        Assert.Equal(new List<string> { "Passed" }, saved.AutoCreateReceiptBy);

        // Đọc lại từ DB: giá trị đã thực sự được lưu chứ không chỉ trả về từ request.
        var reloaded = await SystemSettingService.ReadQcWarehouseSettingsAsync(scope.Context);
        Assert.True(reloaded.RequireBeforeWarehouseReceipt);
        Assert.Equal(ProductionQcRules.AnyApproved, reloaded.ProductionStatusRule);
        Assert.Equal(new List<string> { "Passed" }, reloaded.AutoCreateReceiptBy);
    }

    [Fact]
    public async Task UpdateQcWarehouseSettings_EnablingGate_InitializesQcStatusToNotInspected()
    {
        using var scope = new TestScope();
        await SeedProductionOrderAsync(scope); // QcStatus = null: chưa từng kiểm tra

        var service = new SystemSettingService(scope.Context);
        await service.UpdateQcWarehouseSettingsAsync(
            new UpdateQcWarehouseSettingsRequest
            {
                RequireBeforeWarehouseReceipt = true,
                ProductionStatusRule = ProductionQcRules.AllApproved,
            },
            "tester");

        var order = await scope.Context.ProductionOrders.FindAsync(1UL);
        Assert.Equal(ProductionQcStatus.NotInspected, order!.QcStatus);
    }

    [Fact]
    public async Task UpdateQcWarehouseSettings_WhenAutoCreateWithoutQualities_FallsBackToPassed()
    {
        using var scope = new TestScope();
        var service = new SystemSettingService(scope.Context);

        var saved = await service.UpdateQcWarehouseSettingsAsync(
            new UpdateQcWarehouseSettingsRequest
            {
                RequireBeforeWarehouseReceipt = false,
                ProductionStatusRule = ProductionQcRules.LatestExecution,
                AutoCreateReceipt = true,
                AutoCreateReceiptBy = new List<string>(),
            },
            "tester");

        Assert.Equal(new List<string> { "Passed" }, saved.AutoCreateReceiptBy);
    }
}
