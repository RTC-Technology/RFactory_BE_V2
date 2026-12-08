using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Application.Modules.GoodsReceipt.DTOs;
using RFactory.Application.Modules.GoodsReceipt.Services;
using RFactory.Application.Modules.Inventory.DTOs;
using RFactory.Application.Modules.Inventory.Services;
using RFactory.Application.Modules.Production.DTOs;
using RFactory.Application.Modules.Production.Services;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Exceptions;
using RFactory.Shared.Results;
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

    // ─── Quy đổi ReferenceType/ReferenceId của Phiếu nhập kho thành phẩm ────────
    // `ReferenceId` chuẩn là Lệnh sản xuất; dữ liệu do bản FE cũ tạo ghi id Phiếu kiểm tra
    // (`ReferenceType = InspectionExecution`) vẫn phải quy đổi được, nếu không cổng báo
    // "không tìm thấy Lệnh sản xuất" và bỏ sót số lượng đã nhập kho trước đó.

    [Theory]
    [InlineData(QcWarehouseGateService.ProductionOrderReferenceType, 5UL, 5UL)]
    // Bản FE gửi lên không nhất thiết đúng hoa/thường; nhãn Lệnh sản xuất chỉ cần không
    // trùng nhãn Phiếu kiểm tra là ReferenceId được giữ nguyên.
    [InlineData("productionorder", 5UL, 5UL)]
    // Gần giống nhãn cũ nhưng KHÔNG phải nhãn cũ: so khớp phải là so cả chuỗi, không phải
    // "chứa inspection" — nếu nới lỏng, id 5 sẽ bị đi tra bảng Phiếu kiểm tra rồi trả về null
    // và cổng báo "không tìm thấy Lệnh sản xuất" cho một phiếu vốn hợp lệ.
    [InlineData("inspection execution", 5UL, 5UL)]
    [InlineData("", 5UL, 5UL)]
    [InlineData(null, 5UL, 5UL)]
    [InlineData(QcWarehouseGateService.InspectionExecutionReferenceType, 7UL, 1UL)]
    [InlineData("inspectionexecution", 7UL, 1UL)]
    [InlineData(" InspectionExecution ", 7UL, 1UL)]
    [InlineData(QcWarehouseGateService.InspectionExecutionReferenceType, 999UL, null)]
    [InlineData(QcWarehouseGateService.ProductionOrderReferenceType, 0UL, null)]
    public async Task ResolveProductionOrderId_MapsReferenceToProductionOrder(
        string? referenceType,
        ulong referenceId,
        ulong? expected)
    {
        using var scope = new TestScope();
        scope.Context.InspectionExecutions.Add(Execution(7, 3, 100m, true));
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);
        var resolved = await gate.ResolveProductionOrderIdAsync(referenceType, referenceId);

        Assert.Equal(expected, resolved);
    }

    [Fact]
    public async Task ValidateProductionReceipt_ByInspectionExecutionReference_UsesProductionOrder()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);

        scope.Context.InspectionExecutions.Add(Execution(7, 3, 120m, true));
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);

        var withinApproved = await gate.ValidateProductionReceiptForReferenceAsync(
            QcWarehouseGateService.InspectionExecutionReferenceType, 7, 120m);
        Assert.True(withinApproved.Succeeded);

        var overApproved = await gate.ValidateProductionReceiptForReferenceAsync(
            QcWarehouseGateService.InspectionExecutionReferenceType, 7, 130m);
        Assert.False(overApproved.Succeeded);
        Assert.Contains("vượt quá số lượng được phép nhập kho", overApproved.Error);
    }

    [Fact]
    public async Task ValidateProductionReceipt_ByInspectionExecutionReference_WhenOrderNotApproved_Blocks()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.NotInspected);

        // Phiếu kiểm tra của Lệnh sản xuất 1; Lệnh sản xuất chưa được đồng ý nhập kho.
        scope.Context.InspectionExecutions.Add(Execution(7, 2, 120m));
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);
        var result = await gate.ValidateProductionReceiptForReferenceAsync(
            QcWarehouseGateService.InspectionExecutionReferenceType, 7, 10m);

        Assert.False(result.Succeeded);
        Assert.Contains("chưa được đồng ý nhập kho", result.Error);
    }

    [Fact]
    public async Task ValidateProductionReceipt_ByUnknownInspectionReference_Blocks()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);

        var gate = new QcWarehouseGateService(scope.Context);
        var result = await gate.ValidateProductionReceiptForReferenceAsync(
            QcWarehouseGateService.InspectionExecutionReferenceType, 999, 10m);

        Assert.False(result.Succeeded);
        Assert.Contains("Không tìm thấy Lệnh sản xuất của Phiếu kiểm tra #999", result.Error);
    }

    [Fact]
    public async Task ValidateProductionReceipt_ByProductionOrderReference_UsesReferenceId()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);

        scope.Context.InspectionExecutions.Add(Execution(7, 3, 100m, true));
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);

        // Bản FE mới: ReferenceType = ProductionOrder, ReferenceId = Lệnh sản xuất.
        var ok = await gate.ValidateProductionReceiptForReferenceAsync(
            QcWarehouseGateService.ProductionOrderReferenceType, 1, 100m);
        Assert.True(ok.Succeeded);

        // Chưa chọn Lệnh sản xuất thì vẫn chặn như cũ.
        var noReference = await gate.ValidateProductionReceiptForReferenceAsync(
            QcWarehouseGateService.ProductionOrderReferenceType, null, 10m);
        Assert.False(noReference.Succeeded);
        Assert.Contains("phải chọn Lệnh sản xuất", noReference.Error);
    }

    [Fact]
    public async Task ValidateProductionReceipt_LegacyInspectionReferenceReceiptCountsAsReceived()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);

        scope.Context.InspectionExecutions.Add(Execution(7, 3, 100m, true));

        // Phiếu nhập kho do bản FE cũ tạo: ReferenceId là id Phiếu kiểm tra, không phải Lệnh sản xuất.
        scope.Context.GoodsReceipts.Add(new GoodsReceipt
        {
            Id = 2,
            CreatedBy = "seed",
            ReceiptNo = "PNK00002",
            ReceiptType = ProductionReceiptType,
            ReferenceType = QcWarehouseGateService.InspectionExecutionReferenceType,
            ReferenceId = 7,
            WarehouseId = 1,
            ReceiptDate = DateTime.UtcNow,
        });
        scope.Context.GoodsReceiptDetails.Add(new GoodsReceiptDetail
        {
            Id = 2,
            CreatedBy = "seed",
            GoodsReceiptId = 2,
            ProductId = 1,
            UnitId = 1,
            Quantity = 60m,
            ReceivedQty = 60m,
        });
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);

        // 100 đã kiểm tra đạt - 60 đã nhập = còn 40.
        var overRemaining = await gate.ValidateProductionReceiptForReferenceAsync(
            QcWarehouseGateService.ProductionOrderReferenceType, 1, 50m);
        Assert.False(overRemaining.Succeeded);

        var withinRemaining = await gate.ValidateProductionReceiptForReferenceAsync(
            QcWarehouseGateService.ProductionOrderReferenceType, 1, 40m);
        Assert.True(withinRemaining.Succeeded);

        // Dữ liệu gợi ý cũng phải thấy số đã nhập của phiếu cũ.
        var prefill = await gate.BuildPrefillAsync(7);
        Assert.True(prefill.Succeeded);
        Assert.Equal(60m, prefill.Data!.ReceivedQuantity);
        Assert.Equal(40m, prefill.Data.RemainingQuantity);
    }

    [Fact]
    public async Task ValidateProductionReceiptForReference_WhenGateDisabled_IgnoresReference()
    {
        using var scope = new TestScope();
        await SeedProductionOrderAsync(scope);

        var gate = new QcWarehouseGateService(scope.Context);

        // Thiết lập đang tắt: không chặn kể cả khi tham chiếu không quy đổi được.
        var result = await gate.ValidateProductionReceiptForReferenceAsync(
            QcWarehouseGateService.InspectionExecutionReferenceType, 999, 10m);

        Assert.True(result.Succeeded);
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

    // ─── Một nguồn sự thật cho Trạng thái KTCL ──────────────────────────────────
    // Cột production_order.QcStatus chỉ là bản sao để hiển thị; cổng phải luôn đọc Phiếu kiểm tra.

    [Fact]
    public async Task ValidateProductionReceipt_IgnoresStoredApprovedStatus_WhenInspectionsRejected()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        // Ai đó đã sửa tay cột QcStatus thành "Đồng ý nhập kho".
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);

        // Nhưng phiếu kiểm tra kết luận "Không đồng ý nhập kho".
        scope.Context.InspectionExecutions.Add(Execution(1, 4, 100m, false));
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);
        var result = await gate.ValidateProductionReceiptAsync(1, 10m);

        Assert.False(result.Succeeded);
        Assert.Contains("chưa được đồng ý nhập kho", result.Error);
    }

    [Fact]
    public async Task ValidateProductionReceipt_UsesInspections_WhenStoredStatusIsStale()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        // Cột QcStatus còn "Chưa kiểm tra" (dữ liệu cũ chưa được đồng bộ lại).
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.NotInspected);

        scope.Context.InspectionExecutions.Add(Execution(1, 3, 100m, true));
        await scope.Context.SaveChangesAsync();

        var gate = new QcWarehouseGateService(scope.Context);
        var result = await gate.ValidateProductionReceiptAsync(1, 100m);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task BulkUpdateQcStatus_WhenGateEnabled_RefusesManualOverride()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.NotInspected);

        var service = new ProductionOrderService(scope.Context, scope.Mapper);

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            service.BulkUpdateQcStatusAsync(
                new ProductionOrderBulkQcStatusRequest
                {
                    OrderIds = new List<ulong> { 1 },
                    QcStatus = ProductionQcStatus.Approved,
                },
                "tester"));

        Assert.Contains("tính tự động từ Phiếu kiểm tra", error.Message);

        var order = await scope.Context.ProductionOrders.FindAsync(1UL);
        Assert.Equal(ProductionQcStatus.NotInspected, order!.QcStatus);
    }

    [Fact]
    public async Task BulkUpdateQcStatus_WhenGateDisabled_StillUpdatesStatus()
    {
        using var scope = new TestScope();
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.NotInspected);

        var service = new ProductionOrderService(scope.Context, scope.Mapper);
        var updated = await service.BulkUpdateQcStatusAsync(
            new ProductionOrderBulkQcStatusRequest
            {
                OrderIds = new List<ulong> { 1 },
                QcStatus = ProductionQcStatus.Approved,
            },
            "tester");

        Assert.Equal(1, updated);

        var order = await scope.Context.ProductionOrders.FindAsync(1UL);
        Assert.Equal(ProductionQcStatus.Approved, order!.QcStatus);
    }

    // ─── Một nguồn sự thật cho số lượng ─────────────────────────────────────────
    // "Số lượng nhận" chỉ là bản sao của "Số lượng"; cổng KTCL, tồn kho và quy đổi đơn vị đều tính
    // trên Quantity, nên hai con số khác nhau sẽ để lọt phiếu nhập vượt số lượng đã kiểm tra.

    [Fact]
    public async Task CreateReceipt_MirrorsReceivedQuantityFromQuantity()
    {
        using var scope = new TestScope();
        var service = NewGoodsReceiptService(scope);

        var result = await service.CreateAsync(new CreateGoodsReceiptRequest
        {
            ReceiptNo = "PNK00001",
            WarehouseId = 1,
            ReceiptDate = DateTime.UtcNow,
            ReceiptType = 1,
            GoodsReceiptDetails = new List<GoodsReceiptLineRequest>
            {
                new()
                {
                    ProductId = 1,
                    UnitId = 1,
                    LocationId = 1,
                    LotNo = "LOT01",
                    Quantity = 10m,
                    // Người dùng sửa tay "Số lượng nhận" lệch khỏi "Số lượng".
                    ReceivedQty = 40m,
                },
            },
        });

        Assert.True(result.Succeeded);

        var line = await scope.Context.GoodsReceiptDetails.FirstAsync();
        Assert.Equal(10m, line.Quantity);
        Assert.Equal(10m, line.ReceivedQty);
    }

    [Fact]
    public async Task CreateReceipt_WithNegativeLineQuantity_Blocked_ThoughTheTotalFitsTheAllowance()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);
        scope.Context.InspectionExecutions.Add(Execution(1, 3, 100m, true));
        await scope.Context.SaveChangesAsync();

        var service = NewGoodsReceiptService(scope);
        var result = await service.CreateAsync(new CreateGoodsReceiptRequest
        {
            ReceiptNo = "PNK00002",
            WarehouseId = 1,
            ReceiptDate = DateTime.UtcNow,
            ReceiptType = ProductionReceiptType,
            ReferenceType = QcWarehouseGateService.ProductionOrderReferenceType,
            ReferenceId = 1,
            GoodsReceiptDetails = new List<GoodsReceiptLineRequest>
            {
                // 500 thực sự vào kho, -400 bù lại để tổng chỉ còn 100 — vừa đúng số lượng được phép.
                new() { ProductId = 1, UnitId = 1, LocationId = 1, Quantity = 500m },
                new() { ProductId = 1, UnitId = 1, LocationId = 2, Quantity = -400m },
            },
        });

        Assert.False(result.Succeeded);
        Assert.Contains("không được âm", result.Error);
        Assert.Empty(scope.Context.GoodsReceipts);
    }

    [Fact]
    public async Task UpdateReceipt_WithoutReference_KeepsStoredProductionOrderLink()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);
        scope.Context.InspectionExecutions.Add(Execution(1, 3, 100m, true));
        await scope.Context.SaveChangesAsync();

        var service = NewGoodsReceiptService(scope);
        var created = await service.CreateAsync(new CreateGoodsReceiptRequest
        {
            ReceiptNo = "PNK00003",
            WarehouseId = 1,
            ReceiptDate = DateTime.UtcNow,
            ReceiptType = ProductionReceiptType,
            ReferenceType = QcWarehouseGateService.ProductionOrderReferenceType,
            ReferenceId = 1,
            GoodsReceiptDetails = new List<GoodsReceiptLineRequest>
            {
                new() { ProductId = 1, UnitId = 1, LocationId = 1, Quantity = 40m },
            },
        });
        Assert.True(created.Succeeded);

        // Sửa riêng phần đầu phiếu: payload không gửi lại ReceiptType/ReferenceType/ReferenceId.
        var updated = await service.UpdateAsync(created.Data!.Id, new UpdateGoodsReceiptRequest
        {
            ReceiptNo = "PNK00003",
            WarehouseId = 1,
            ReceiptDate = DateTime.UtcNow,
            Remark = "sửa riêng phần đầu phiếu",
        });

        Assert.True(updated.Succeeded);

        var stored = await scope.Context.GoodsReceipts.FindAsync(created.Data!.Id);
        Assert.Equal(ProductionReceiptType, stored!.ReceiptType);
        Assert.Equal(QcWarehouseGateService.ProductionOrderReferenceType, stored.ReferenceType);
        Assert.Equal(1L, stored.ReferenceId);

        // Phiếu vẫn được cộng vào số lượng đã nhập của lệnh: còn 60 trong 100.
        var gate = new QcWarehouseGateService(scope.Context);
        Assert.True((await gate.ValidateProductionReceiptAsync(1, 60m)).Succeeded);
        Assert.False((await gate.ValidateProductionReceiptAsync(1, 70m)).Succeeded);
    }

    [Fact]
    public async Task UpdateReceipt_WithoutReceiptType_IsStillGatedAsProductionReceipt()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);
        scope.Context.InspectionExecutions.Add(Execution(1, 3, 100m, true));
        await scope.Context.SaveChangesAsync();

        var service = NewGoodsReceiptService(scope);
        var created = await service.CreateAsync(new CreateGoodsReceiptRequest
        {
            ReceiptNo = "PNK00004",
            WarehouseId = 1,
            ReceiptDate = DateTime.UtcNow,
            ReceiptType = ProductionReceiptType,
            ReferenceType = QcWarehouseGateService.ProductionOrderReferenceType,
            ReferenceId = 1,
            GoodsReceiptDetails = new List<GoodsReceiptLineRequest>
            {
                new() { ProductId = 1, UnitId = 1, LocationId = 1, Quantity = 40m },
            },
        });
        Assert.True(created.Succeeded);

        // ReceiptType để trống (0) trong payload: phiếu đang lưu vẫn là phiếu thành phẩm, nên cổng
        // phải chạy và chặn 200 so với 100 đã kiểm tra đạt.
        var updated = await service.UpdateAsync(created.Data!.Id, new UpdateGoodsReceiptRequest
        {
            ReceiptNo = "PNK00004",
            WarehouseId = 1,
            ReceiptDate = DateTime.UtcNow,
            GoodsReceiptDetails = new List<GoodsReceiptLineRequest>
            {
                new() { ProductId = 1, UnitId = 1, LocationId = 1, Quantity = 200m },
            },
        });

        Assert.False(updated.Succeeded);
        Assert.Contains("vượt quá số lượng được phép nhập kho", updated.Error);

        var stored = await scope.Context.GoodsReceipts.FindAsync(created.Data!.Id);
        Assert.Equal(ProductionReceiptType, stored!.ReceiptType);
        Assert.Equal(1L, stored.ReferenceId);
    }

    [Fact]
    public async Task UpdateReceipt_LegacyInspectionReference_IsNotRelabelledAsProductionOrder()
    {
        using var scope = new TestScope();
        await EnableQcGateAsync(scope);
        await SeedProductionOrderAsync(scope, qcStatus: ProductionQcStatus.Approved);
        scope.Context.InspectionExecutions.Add(Execution(7, 3, 100m, true));

        // Phiếu do bản FE cũ lập: ReferenceType = 'InspectionExecution', ReferenceId = Phiếu kiểm tra.
        scope.Context.GoodsReceipts.Add(new GoodsReceipt
        {
            Id = 1,
            CreatedBy = "seed",
            ReceiptNo = "PNK00006",
            ReceiptType = ProductionReceiptType,
            ReferenceType = QcWarehouseGateService.InspectionExecutionReferenceType,
            ReferenceId = 7,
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
            Quantity = 40m,
            ReceivedQty = 40m,
        });
        await scope.Context.SaveChangesAsync();

        var service = NewGoodsReceiptService(scope);

        // Bản FE mới gửi nhãn 'ProductionOrder' nhưng vẫn giữ nguyên id Phiếu kiểm tra. Đổi nhãn mà
        // không đổi id sẽ khiến cổng đi tìm Lệnh sản xuất #7 (không tồn tại) thay vì Lệnh #1.
        var updated = await service.UpdateAsync(1, new UpdateGoodsReceiptRequest
        {
            ReceiptNo = "PNK00006",
            WarehouseId = 1,
            ReceiptDate = DateTime.UtcNow,
            ReceiptType = ProductionReceiptType,
            ReferenceType = QcWarehouseGateService.ProductionOrderReferenceType,
            ReferenceId = 7,
        });

        Assert.True(updated.Succeeded);

        var stored = await scope.Context.GoodsReceipts.FindAsync(1UL);
        Assert.Equal(QcWarehouseGateService.InspectionExecutionReferenceType, stored!.ReferenceType);
        Assert.Equal(7L, stored.ReferenceId);
    }

    /// <summary>
    /// <see cref="GoodsReceiptService"/> trên kho InMemory; phần sinh bút toán kho được thay bằng
    /// stub vì test này chỉ quan tâm số lượng trên dòng phiếu.
    /// </summary>
    private static GoodsReceiptService NewGoodsReceiptService(TestScope scope)
        => new(
            scope.Repo<GoodsReceipt>(),
            scope.Repo<GoodsReceiptDetail>(),
            scope.Repo<Inventory>(),
            scope.Repo<InventoryTransaction>(),
            new StubInventoryTransactionService(),
            scope.UnitOfWork,
            scope.Mapper,
            new QcWarehouseGateService(scope.Context));

    private sealed class StubInventoryTransactionService : IInventoryTransactionService
    {
        public Task<List<InventoryTransactionDto>> GetAllAsync(CancellationToken ct = default)
            => Task.FromResult(new List<InventoryTransactionDto>());

        public Task<InventoryTransactionDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
            => Task.FromResult<InventoryTransactionDto?>(null);

        public Task<Result<InventoryTransactionDto>> CreateAsync(
            CreateInventoryTransactionRequest request, CancellationToken ct = default)
            => Task.FromResult(Result<InventoryTransactionDto>.Failure("not used"));

        public Task<Result<InventoryTransactionDto>> UpdateAsync(
            ulong id, UpdateInventoryTransactionRequest request, CancellationToken ct = default)
            => Task.FromResult(Result<InventoryTransactionDto>.Failure("not used"));

        public Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
            => Task.FromResult(Result.Failure("not used"));

        public List<InventoryTransaction> BuildTransactionChanges(
            IEnumerable<CreateInventoryTransactionRequest> oldLines,
            IEnumerable<CreateInventoryTransactionRequest> newLines,
            Func<CreateInventoryTransactionRequest, InventoryTransactionActionType, InventoryTransaction> createTransaction,
            CancellationToken ct = default)
            => new();
    }
}
