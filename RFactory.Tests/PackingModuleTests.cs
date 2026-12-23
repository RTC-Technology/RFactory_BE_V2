using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Application.Modules.MasterData.DTOs;
using RFactory.Application.Modules.MasterData.Services;
using RFactory.Application.Modules.Packing.DTOs;
using RFactory.Application.Modules.Packing.Services;
using RFactory.Application.Modules.QrCode.Services;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Constants;
using RFactory.Shared.Exceptions;
using Xunit;

namespace RFactory.Tests;

public class PackingModuleTests
{
    [Fact]
    public void PermissionCatalog_ContainsAllPackingGroups()
    {
        foreach (var groupCode in new[] { "packing-bom", "packing-order", "packing-execution" })
        {
            var group = PermissionCatalog.Groups.FirstOrDefault(g => g.Code == groupCode);
            Assert.NotNull(group);
            Assert.NotEmpty(group!.Permissions);
        }

        Assert.Contains(PermissionCodes.PackingBom.View, PermissionCatalog.AllCodes);
        Assert.Contains(PermissionCodes.PackingOrder.Approve, PermissionCatalog.AllCodes);
        Assert.Contains(PermissionCodes.PackingExecution.Add, PermissionCatalog.AllCodes);
    }

    [Fact]
    public async Task PackingSettings_And_BarcodeConfig_RoundTrip()
    {
        using var scope = new TestScope();
        var svc = new SystemSettingService(scope.Context);

        var updated = await svc.UpdatePackingSettingsAsync(new UpdatePackingSettingsRequest
        {
            EnableManagement = true,
            EnableMinMaxConversion = true,
            PrePackQtyVariancePolicy = PackingQtyVariancePolicies.WarnAndBlock,
        }, "admin");

        Assert.True(updated.EnableManagement);
        Assert.True(updated.EnableMinMaxConversion);
        Assert.Equal(PackingQtyVariancePolicies.WarnAndBlock, updated.PrePackQtyVariancePolicy);

        var bc = await svc.UpdatePackingBarcodeConfigAsync(new UpdatePackingBarcodeConfigRequest
        {
            Separator = ";",
            Fields = new List<string> { PackingBarcodeFieldKeys.PackageCode, PackingBarcodeFieldKeys.LotNo, PackingBarcodeFieldKeys.ActualPrePackQty },
        }, "admin");

        Assert.Equal(";", bc.Separator);
        Assert.Equal(3, bc.Fields.Count);
    }

    [Fact]
    public async Task PackingBom_DefaultUniqueness_Clone_And_ExcelExport()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);

        var settingSvc = new SystemSettingService(scope.Context);
        await settingSvc.UpdatePackingSettingsAsync(new UpdatePackingSettingsRequest
        {
            EnableManagement = true,
            EnableMinMaxConversion = true,
            PrePackQtyVariancePolicy = PackingQtyVariancePolicies.WarnAndAllow,
        }, "admin");

        var bomSvc = new PackingBomService(scope.Context);

        var bom1 = await bomSvc.CreateAsync(new SavePackingBomRequest
        {
            BomName = "BOM Đóng gói Xi măng chuẩn",
            ProductId = 10,
            PrePackUnitId = 1,
            PackUnitId = 2,
            ConversionRate = 20m,
            MinConversionRate = 18m,
            MaxConversionRate = 22m,
            LengthCm = 50m,
            WidthCm = 40m,
            HeightCm = 30m,
            WeightKg = 1000m,
            IsDefault = true,
            IsActive = true,
            Materials = new List<SavePackingBomMaterialRequest>
            {
                new() { MaterialProductId = 20, UnitId = 1, QuantityPerPack = 1m, FixedWastage = 0m, WastageRatePercent = 5m },
            },
        }, "admin");

        Assert.Equal("BOMDG00001", bom1.BomCode);
        Assert.True(bom1.IsDefault);
        Assert.Single(bom1.Materials);

        // Second default for same tuple should unset first default
        var bom2 = await bomSvc.CreateAsync(new SavePackingBomRequest
        {
            BomName = "BOM Đóng gói Xi măng V2",
            ProductId = 10,
            PrePackUnitId = 1,
            PackUnitId = 2,
            ConversionRate = 20m,
            MinConversionRate = 19m,
            MaxConversionRate = 21m,
            IsDefault = true,
            IsActive = true,
            Materials = new List<SavePackingBomMaterialRequest>(),
        }, "admin");

        var reloaded1 = await bomSvc.GetByIdAsync(bom1.Id);
        Assert.False(reloaded1!.IsDefault);
        Assert.True(bom2.IsDefault);

        var cloned = await bomSvc.CloneAsync(bom1.Id, "admin");
        Assert.Equal("BOMDG00003", cloned.BomCode);
        Assert.False(cloned.IsDefault);
        Assert.Single(cloned.Materials);

        var bytes = await bomSvc.ExportExcelAsync();
        Assert.True(bytes.Length > 0);
    }

    [Fact]
    public async Task PackingOrder_EndToEnd_Packages_Reallocate_Record_And_WarehouseDocs()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);

        var settingSvc = new SystemSettingService(scope.Context);
        await settingSvc.UpdatePackingSettingsAsync(new UpdatePackingSettingsRequest
        {
            EnableManagement = true,
            EnableMinMaxConversion = true,
            PrePackQtyVariancePolicy = PackingQtyVariancePolicies.WarnAndAllow,
        }, "admin");

        var bomSvc = new PackingBomService(scope.Context);
        var bom = await bomSvc.CreateAsync(new SavePackingBomRequest
        {
            BomName = "BOM 20 Bao / Pallet",
            ProductId = 10,
            PrePackUnitId = 1,
            PackUnitId = 2,
            ConversionRate = 20m,
            MinConversionRate = 10m,
            MaxConversionRate = 25m,
            IsDefault = true,
            IsActive = true,
            Materials = new List<SavePackingBomMaterialRequest>
            {
                new() { MaterialProductId = 20, UnitId = 1, QuantityPerPack = 2m, FixedWastage = 1m, WastageRatePercent = 10m },
            },
        }, "admin");

        var orderSvc = new PackingOrderService(scope.Context);
        var prefill = await orderSvc.PrefillFromProductionOrdersAsync(new List<ulong> { 100 });
        Assert.Single(prefill.PrePackItems);
        Assert.Equal(50m, prefill.PrePackItems[0].PrePackQty);
        Assert.Equal(bom.Id, prefill.PrePackItems[0].PackingBomId);

        prefill.AssigneeEmployeeId = 30;
        var order = await orderSvc.CreateAsync(prefill, "admin");

        // 50 pre-pack qty / conversion 20 => ceil(50/20) = 3 planned; min 10 => maxPack = 5
        Assert.Equal(3m, order.PrePackItems[0].PlannedPackQty);
        Assert.Equal(5m, order.PrePackItems[0].MaxPackQty);
        // Material: std = 2*3 = 6, waste = 6*10% + 1 = 1.6, req = 7.6
        Assert.Single(order.Materials);
        Assert.Equal(7.6m, order.Materials[0].RequiredQty);

        // Generate packages -> 5 rows (MaxPackQty) with code NM01-LDG00001-0001..0005
        order = await orderSvc.GeneratePackagesAsync(order.Id, "admin");
        Assert.Equal(5, order.Packages.Count);
        Assert.Equal("NM01-LDG00001-0001", order.Packages[0].PackageCode);
        Assert.Equal(20m, order.Packages[0].ActualPrePackQty);
        Assert.Equal(20m, order.Packages[1].ActualPrePackQty);
        Assert.Equal(10m, order.Packages[2].ActualPrePackQty);
        Assert.Equal(0m, order.Packages[3].ActualPrePackQty);

        // Reallocate row 1 from 20 to 15 => row 2 gets 20, row 3 gets 15
        order = await orderSvc.ReallocatePackageQtyAsync(order.Id, new ReallocatePackageQtyRequest
        {
            PackageId = order.Packages[0].Id,
            NewActualPrePackQty = 15m,
        }, "admin");
        Assert.Equal(15m, order.Packages[0].ActualPrePackQty);
        Assert.Equal(20m, order.Packages[1].ActualPrePackQty);
        Assert.Equal(15m, order.Packages[2].ActualPrePackQty);

        // Create Goods Issue for packaging materials
        var issueDoc = await orderSvc.CreateGoodsIssueAsync(order.Id, new CreatePackingGoodsIssueRequest
        {
            WarehouseId = 5,
        }, "admin");
        Assert.StartsWith("YCVT-LDG00001", issueDoc.DocumentNo);
        Assert.Equal(7.6m, issueDoc.TotalQuantity);

        // Record result for first 2 packages (1 Pass, 1 Fail)
        order = await orderSvc.RecordResultsAsync(order.Id, new RecordPackingResultsRequest
        {
            EmployeeId = 30,
            DurationSeconds = 1800,
            Lines = new List<RecordPackingResultLineRequest>
            {
                new() { PackageId = order.Packages[0].Id, QcResult = 1 },
                new() { PackageCode = order.Packages[1].PackageCode, QcResult = 2 },
            },
        }, "admin");

        Assert.Equal(2, order.Status); // InProgress
        Assert.Equal(2, order.PackedPackages);
        Assert.Equal(1, order.PassedPackages);
        Assert.Equal(1, order.FailedPackages);
        Assert.Equal(40m, order.OverallProgressPercent);
        Assert.Single(order.EmployeeProgress);

        // Cannot regenerate packages once any is packed
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.GeneratePackagesAsync(order.Id, "admin"));

        // Mark printed
        order = await orderSvc.MarkPackagesPrintedAsync(order.Id, new MarkPackagesPrintedRequest
        {
            PackageIds = new List<ulong> { order.Packages[0].Id },
        }, "admin");
        Assert.True(order.Packages[0].IsPrinted);
        Assert.Equal(1, order.Packages[0].PrintCount);

        // Create Goods Receipt -> only 1 passed packed package eligible
        var rcDoc = await orderSvc.CreateGoodsReceiptAsync(order.Id, new CreatePackingGoodsReceiptRequest
        {
            WarehouseId = 5,
        }, "admin");
        Assert.StartsWith("PNK-LDG00001", rcDoc.DocumentNo);
        Assert.Equal(1m, rcDoc.TotalQuantity);

        var excel = await orderSvc.ExportExcelAsync();
        Assert.True(excel.Length > 0);
    }

    [Fact]
    public async Task PackingBom_And_Order_SoftDeleteCodeReuse_ThrowsBusinessException()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);
        var bomSvc = new PackingBomService(scope.Context);

        var bom = await bomSvc.CreateAsync(new SavePackingBomRequest
        {
            BomCode = "BOM-EDGE-01",
            BomName = "BOM Edge Test",
            ProductId = 10,
            PrePackUnitId = 1,
            PackUnitId = 2,
            ConversionRate = 10m,
            IsActive = true,
            Materials = new List<SavePackingBomMaterialRequest>(),
        }, "admin");

        Assert.True(await bomSvc.DeleteAsync(bom.Id));
        await Assert.ThrowsAsync<BusinessException>(() => bomSvc.CreateAsync(new SavePackingBomRequest
        {
            BomCode = "BOM-EDGE-01",
            BomName = "BOM Edge Test Reuse",
            ProductId = 10,
            PrePackUnitId = 1,
            PackUnitId = 2,
            ConversionRate = 10m,
            IsActive = true,
            Materials = new List<SavePackingBomMaterialRequest>(),
        }, "admin"));

        var orderSvc = new PackingOrderService(scope.Context);
        var order = await orderSvc.CreateAsync(new SavePackingOrderRequest
        {
            OrderNo = "LDG-EDGE-01",
            SourceType = "MANUAL",
            PrePackItems = new List<SavePackingOrderPrePackItemRequest>
            {
                new() { ProductId = 10, PrePackUnitId = 1, PackUnitId = 2, PrePackQty = 20m, ConversionRate = 10m },
            },
        }, "admin");

        Assert.True(await orderSvc.DeleteAsync(order.Id));
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.CreateAsync(new SavePackingOrderRequest
        {
            OrderNo = "LDG-EDGE-01",
            SourceType = "MANUAL",
            PrePackItems = new List<SavePackingOrderPrePackItemRequest>
            {
                new() { ProductId = 10, PrePackUnitId = 1, PackUnitId = 2, PrePackQty = 20m, ConversionRate = 10m },
            },
        }, "admin"));
    }

    [Fact]
    public async Task PackingOrder_Update_ClearsStaleUnpackedPackages_And_EnforcesMinMaxAndQrScan()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);

        var settingSvc = new SystemSettingService(scope.Context);
        await settingSvc.UpdatePackingSettingsAsync(new UpdatePackingSettingsRequest
        {
            EnableManagement = true,
            EnableMinMaxConversion = true,
            PrePackQtyVariancePolicy = PackingQtyVariancePolicies.WarnAndBlock,
        }, "admin");
        await settingSvc.UpdatePackingBarcodeConfigAsync(new UpdatePackingBarcodeConfigRequest
        {
            Separator = ";",
            Fields = new List<string> { PackingBarcodeFieldKeys.LotNo, PackingBarcodeFieldKeys.PackageCode, PackingBarcodeFieldKeys.ExpiryDate },
        }, "admin");

        var bomSvc = new PackingBomService(scope.Context);
        var bom = await bomSvc.CreateAsync(new SavePackingBomRequest
        {
            BomName = "BOM Edge MinMax",
            ProductId = 10,
            PrePackUnitId = 1,
            PackUnitId = 2,
            ConversionRate = 20m,
            MinConversionRate = 10m,
            MaxConversionRate = 25m,
            IsDefault = true,
            IsActive = true,
            Materials = new List<SavePackingBomMaterialRequest>
            {
                new() { MaterialProductId = 20, UnitId = 1, QuantityPerPack = 1m },
            },
        }, "admin");

        var orderSvc = new PackingOrderService(scope.Context);
        var order = await orderSvc.CreateAsync(new SavePackingOrderRequest
        {
            SourceType = "MANUAL",
            FactoryId = 1,
            AssigneeEmployeeId = 30,
            PrePackItems = new List<SavePackingOrderPrePackItemRequest>
            {
                new() { ProductId = 10, PrePackUnitId = 1, PackingBomId = bom.Id, LotNo = "LOT-QR", PrePackQty = 50m, ConversionRate = 20m, MinConversionRate = 10m, MaxConversionRate = 25m },
            },
        }, "admin");

        order = await orderSvc.GeneratePackagesAsync(order.Id, "admin");
        Assert.Equal(5, order.Packages.Count);

        // Reallocate above MaxConversionRate (28 > 25) -> throws BusinessException
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.ReallocatePackageQtyAsync(order.Id, new ReallocatePackageQtyRequest
        {
            PackageId = order.Packages[0].Id,
            NewActualPrePackQty = 28m,
        }, "admin"));
        scope.Context.ChangeTracker.Clear();

        // Updating PrePackItems while unpacked clears old stale packages cleanly
        order = await orderSvc.UpdateAsync(order.Id, new SavePackingOrderRequest
        {
            SourceType = "MANUAL",
            FactoryId = 1,
            AssigneeEmployeeId = 30,
            PrePackItems = new List<SavePackingOrderPrePackItemRequest>
            {
                new() { ProductId = 10, PrePackUnitId = 1, PackingBomId = bom.Id, LotNo = "LOT-QR", PrePackQty = 40m, ConversionRate = 20m, MinConversionRate = 10m, MaxConversionRate = 25m },
            },
        }, "admin");
        Assert.Empty(order.Packages);

        order = await orderSvc.GeneratePackagesAsync(order.Id, "admin");
        Assert.Equal(4, order.Packages.Count); // ceil(40 / 10) = 4

        // Under WarnAndBlock, changing ActualPrePackQty away from standard ConversionRate (20 -> 15) blocks RecordResults
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.RecordResultsAsync(order.Id, new RecordPackingResultsRequest
        {
            EmployeeId = 30,
            DurationSeconds = 60,
            Lines = new List<RecordPackingResultLineRequest>
            {
                new() { PackageId = order.Packages[0].Id, ActualPrePackQty = 15m, QcResult = 1 },
            },
        }, "admin"));
        scope.Context.ChangeTracker.Clear();

        // Scanning delimited payload where PackageCode is NOT the first segment succeeds
        var pkgCode = order.Packages[0].PackageCode;
        order = await orderSvc.RecordResultsAsync(order.Id, new RecordPackingResultsRequest
        {
            EmployeeId = 30,
            DurationSeconds = 120,
            Lines = new List<RecordPackingResultLineRequest>
            {
                new() { ScanPayload = $"LOT-QR;{pkgCode};2027-01-01", QcResult = 1 },
            },
        }, "admin");
        Assert.Equal(1, order.PackedPackages);

        // Receipt numbering increments past soft-deleted receipt
        var rc1 = await orderSvc.CreateGoodsReceiptAsync(order.Id, new CreatePackingGoodsReceiptRequest { WarehouseId = 5 }, "admin");
        Assert.EndsWith("-01", rc1.DocumentNo);
        var rcEntity1 = await scope.Context.GoodsReceipts.FindAsync((ulong)rc1.DocumentId);
        rcEntity1!.IsDeleted = true;
        await scope.Context.SaveChangesAsync();

        order = await orderSvc.RecordResultsAsync(order.Id, new RecordPackingResultsRequest
        {
            EmployeeId = 30,
            DurationSeconds = 120,
            Lines = new List<RecordPackingResultLineRequest>
            {
                new() { PackageId = order.Packages[1].Id, QcResult = 1 },
            },
        }, "admin");
        var rc2 = await orderSvc.CreateGoodsReceiptAsync(order.Id, new CreatePackingGoodsReceiptRequest { WarehouseId = 5 }, "admin");
        Assert.EndsWith("-02", rc2.DocumentNo);
    }

    [Fact]
    public async Task PackingOrder_CancelledGuards_MultiEmployeeBatchDuration_And_LockAfterReceipt()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);
        scope.Context.Employees.Add(new Employee
        {
            Id = 31,
            EmployeeCode = "NV02",
            FullName = "Lê Thị C",
            Status = 1,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });
        await scope.Context.SaveChangesAsync();

        var settingSvc = new SystemSettingService(scope.Context);
        await settingSvc.UpdatePackingSettingsAsync(new UpdatePackingSettingsRequest
        {
            EnableManagement = true,
            EnableMinMaxConversion = true,
            PrePackQtyVariancePolicy = PackingQtyVariancePolicies.WarnAndAllow,
        }, "admin");

        var bomSvc = new PackingBomService(scope.Context);
        var bom = await bomSvc.CreateAsync(new SavePackingBomRequest
        {
            BomName = "BOM Batch Duration",
            ProductId = 10,
            PrePackUnitId = 1,
            PackUnitId = 2,
            ConversionRate = 20m,
            MinConversionRate = 10m,
            MaxConversionRate = 25m,
            IsDefault = true,
            IsActive = true,
            Materials = new List<SavePackingBomMaterialRequest>
            {
                new() { MaterialProductId = 20, UnitId = 1, QuantityPerPack = 1m },
            },
        }, "admin");

        // Disable min/max check temporarily, verify out-of-range bounds are still rejected
        await settingSvc.UpdatePackingSettingsAsync(new UpdatePackingSettingsRequest { EnableManagement = true, EnableMinMaxConversion = false }, "admin");
        await Assert.ThrowsAsync<BusinessException>(() => bomSvc.CreateAsync(new SavePackingBomRequest
        {
            BomName = "Invalid Bounds BOM",
            ProductId = 10,
            PrePackUnitId = 1,
            PackUnitId = 2,
            ConversionRate = 20m,
            MinConversionRate = 25m,
            IsActive = true,
            Materials = new List<SavePackingBomMaterialRequest>(),
        }, "admin"));

        await settingSvc.UpdatePackingSettingsAsync(new UpdatePackingSettingsRequest
        {
            EnableManagement = true,
            EnableMinMaxConversion = true,
            PrePackQtyVariancePolicy = PackingQtyVariancePolicies.WarnAndAllow,
        }, "admin");

        var orderSvc = new PackingOrderService(scope.Context);

        // Cancelled order rejects mutating operations
        var cancelledOrder = await orderSvc.CreateAsync(new SavePackingOrderRequest
        {
            SourceType = "MANUAL",
            PrePackItems = new List<SavePackingOrderPrePackItemRequest>
            {
                new() { ProductId = 10, PrePackUnitId = 1, PackingBomId = bom.Id, PrePackQty = 20m, ConversionRate = 20m },
            },
        }, "admin");
        cancelledOrder = await orderSvc.ChangeStatusAsync(cancelledOrder.Id, 5, "admin");
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.GeneratePackagesAsync(cancelledOrder.Id, "admin"));
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.CreateGoodsIssueAsync(cancelledOrder.Id, new CreatePackingGoodsIssueRequest { WarehouseId = 5 }, "admin"));
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.CreateGoodsReceiptAsync(cancelledOrder.Id, new CreatePackingGoodsReceiptRequest { WarehouseId = 5 }, "admin"));
        Assert.True(await orderSvc.DeleteAsync(cancelledOrder.Id));

        // BOM still in use if another order references it; deleting that order releases it
        var mainOrder = await orderSvc.CreateAsync(new SavePackingOrderRequest
        {
            SourceType = "MANUAL",
            PrePackItems = new List<SavePackingOrderPrePackItemRequest>
            {
                new() { ProductId = 10, PrePackUnitId = 1, PackingBomId = bom.Id, PrePackQty = 50m, ConversionRate = 20m, MinConversionRate = 10m, MaxConversionRate = 25m },
            },
        }, "admin");
        await Assert.ThrowsAsync<BusinessException>(() => bomSvc.DeleteAsync(bom.Id));

        mainOrder = await orderSvc.GeneratePackagesAsync(mainOrder.Id, "admin");
        // No false variance warning when remainder package equals ExpectedPrePackQty
        Assert.Empty(mainOrder.VarianceWarnings);

        // Employee 30 records 2 packages (1 Pass, 1 Fail) in a single 600s batch -> TotalDurationSeconds stays 600 (not 1200)
        mainOrder = await orderSvc.RecordResultsAsync(mainOrder.Id, new RecordPackingResultsRequest
        {
            EmployeeId = 30,
            DurationSeconds = 600,
            Lines = new List<RecordPackingResultLineRequest>
            {
                new() { PackageId = mainOrder.Packages[0].Id, QcResult = 1 },
                new() { PackageId = mainOrder.Packages[1].Id, QcResult = 2 },
            },
        }, "admin");

        Assert.Single(mainOrder.EmployeeProgress);
        Assert.Equal(600, mainOrder.EmployeeProgress[0].TotalDurationSeconds);

        // Receiving Pkg[0] locks it against further RecordResults edits
        await orderSvc.CreateGoodsReceiptAsync(mainOrder.Id, new CreatePackingGoodsReceiptRequest { WarehouseId = 5 }, "admin");
        await Assert.ThrowsAsync<BusinessException>(() => orderSvc.RecordResultsAsync(mainOrder.Id, new RecordPackingResultLineRequest[]
        {
            new() { PackageId = mainOrder.Packages[0].Id, QcResult = 2 },
        } is var arr ? new RecordPackingResultsRequest { EmployeeId = 30, DurationSeconds = 60, Lines = arr.ToList() } : null!, "admin"));
        scope.Context.ChangeTracker.Clear();

        // Can still flip Fail -> Pass on unreceived Pkg[1] and Employee 31 completes remaining packages -> auto-complete (Status = 3)
        mainOrder = await orderSvc.RecordResultsAsync(mainOrder.Id, new RecordPackingResultsRequest
        {
            EmployeeId = 31,
            DurationSeconds = 300,
            Lines = mainOrder.Packages.Skip(1).Select(p => new RecordPackingResultLineRequest { PackageId = p.Id, QcResult = 1 }).ToList(),
        }, "admin");

        Assert.Equal(3, mainOrder.Status);
        Assert.Equal(2, mainOrder.EmployeeProgress.Count);
        Assert.Equal(100m, mainOrder.OverallProgressPercent);

        // Excel workbook actually contains valid sheets
        var xlsx = await orderSvc.ExportExcelAsync();
        using var wb = new XLWorkbook(new MemoryStream(xlsx));
        Assert.True(wb.Worksheets.Contains("Lệnh đóng gói"));
        Assert.True(wb.Worksheets.Contains("Sản phẩm đóng gói"));
    }

    [Fact]
    public async Task QrCodeService_And_LabelTemplate_CustomSeparator_And_SoftDeleteReuse()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);

        var tplSvc = new LabelTemplateService(scope.Context);
        var createdTpl = await tplSvc.CreateAsync(new LabelTemplateRequest
        {
            TemplateCode = "LBL-PACK-EDGE",
            TemplateName = "Tem Thùng Carton",
            EntityType = "PACKING_PACKAGE",
            WidthMm = 100m,
            HeightMm = 60m,
            IsDefault = true,
            IsActive = true,
            ShowQr = true,
        });
        Assert.True(createdTpl.Succeeded);
        Assert.True((await tplSvc.DeleteAsync(createdTpl.Data!.Id)).Succeeded);

        var dupTpl = await tplSvc.CreateAsync(new LabelTemplateRequest
        {
            TemplateCode = "LBL-PACK-EDGE",
            TemplateName = "Tem Trùng Mã Đã Xóa",
            EntityType = "PACKING_PACKAGE",
        });
        Assert.False(dupTpl.Succeeded);

        var settingSvc = new SystemSettingService(scope.Context);
        await settingSvc.UpdatePackingBarcodeConfigAsync(new UpdatePackingBarcodeConfigRequest
        {
            Separator = ";",
            Fields = new List<string> { PackingBarcodeFieldKeys.LotNo, PackingBarcodeFieldKeys.PackageCode, PackingBarcodeFieldKeys.ProductCode },
        }, "admin");

        var bomSvc = new PackingBomService(scope.Context);
        var bom = await bomSvc.CreateAsync(new SavePackingBomRequest
        {
            BomName = "BOM Toggle Default",
            ProductId = 10,
            PrePackUnitId = 1,
            PackUnitId = 2,
            ConversionRate = 10m,
            IsDefault = true,
            IsActive = true,
            Materials = new List<SavePackingBomMaterialRequest>(),
        }, "admin");

        var orderSvc = new PackingOrderService(scope.Context);
        var order = await orderSvc.CreateAsync(new SavePackingOrderRequest
        {
            SourceType = "MANUAL",
            PrePackItems = new List<SavePackingOrderPrePackItemRequest>
            {
                new() { ProductId = 10, PrePackUnitId = 1, PackingBomId = bom.Id, LotNo = "LOT-QR2", PrePackQty = 20m, ConversionRate = 10m },
            },
        }, "admin");
        order = await orderSvc.GeneratePackagesAsync(order.Id, "admin");

        var pkgCode = order.Packages[0].PackageCode;
        var qrSvc = new QrCodeService(scope.Context);

        // Scan payload where PackageCode is in middle token and delimited with ';'
        var scanRes = await qrSvc.ScanAndLookupAsync($"LOT-QR2;{pkgCode};XM01");
        Assert.True(scanRes.Succeeded);
        Assert.True(scanRes.Data!.Found);
        Assert.Equal("PACKING_PACKAGE", scanRes.Data.EntityType);
        Assert.Equal(pkgCode, scanRes.Data.Code);

        var directLookup = await orderSvc.LookupPackageByPayloadAsync($"LOT-QR2;{pkgCode};XM01");
        Assert.NotNull(directLookup);
        Assert.Equal(pkgCode, directLookup!.PackageCode);

        // Toggling BOM inactive automatically clears IsDefault
        var deactivated = await bomSvc.ToggleActiveAsync(bom.Id, false, "admin");
        Assert.False(deactivated.IsActive);
        Assert.False(deactivated.IsDefault);
    }

    private static async Task SeedMasterDataAsync(TestScope scope)
    {
        scope.Context.Factories.Add(new Factory
        {
            Id = 1,
            FactoryCode = "NM01",
            FactoryName = "Nhà máy 1",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });

        scope.Context.Units.AddRange(
            new Unit { Id = 1, UnitCode = "BAO", UnitName = "Bao", IsActive = true, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" },
            new Unit { Id = 2, UnitCode = "PLT", UnitName = "Pallet", IsActive = true, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" }
        );

        scope.Context.Products.AddRange(
            new Product { Id = 10, ProductCode = "XM01", ProductName = "Xi măng PCB40", DefaultUnitId = 1, Status = 1, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" },
            new Product { Id = 20, ProductCode = "TEM01", ProductName = "Tem nhãn & Màng co", DefaultUnitId = 1, Status = 1, CreatedDate = DateTime.UtcNow, CreatedBy = "seed" }
        );

        scope.Context.Employees.Add(new Employee
        {
            Id = 30,
            EmployeeCode = "NV01",
            FullName = "Nguyễn Văn A",
            Status = 1,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });

        scope.Context.Warehouses.Add(new Warehouse
        {
            Id = 5,
            WarehouseCode = "KHO01",
            WarehouseName = "Kho thành phẩm",
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });

        scope.Context.ProductionOrders.Add(new ProductionOrder
        {
            Id = 100,
            OrderNo = "LSX0001",
            ProductId = 10,
            UnitId = 1,
            FactoryId = 1,
            PlannedQuantity = 50m,
            CompletedQuantity = 50m,
            BatchNo = "LOT-2026-01",
            PlannedStartDate = new DateTime(2026, 8, 1),
            PlannedEndDate = new DateTime(2026, 8, 15),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });

        await scope.Context.SaveChangesAsync();
    }
}
