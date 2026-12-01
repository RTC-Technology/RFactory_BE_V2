using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using RFactory.Application.Modules.Quality.DTOs;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Exceptions;
using Xunit;

namespace RFactory.Tests;

public class QualityInspectionRequestServiceTests
{
    [Fact]
    public async Task CreateAsync_PostProduction_EnrichesOrderAndComputesUnitConversion()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);

        var service = new QualityInspectionRequestService(scope.Context, scope.Mapper);

        var created = await service.CreateAsync(new QualityInspectionRequestSaveRequest
        {
            RequestDate = new DateTime(2026, 12, 1),
            InspectionDueDate = new DateTime(2026, 12, 2),
            InspectionPurpose = 1,
            InspectionObject = 1,
            ProductionOrderId = 10,
            StatisticTicketNo = "TKSX00448",
            RequesterId = 1,
            RequestingDepartmentId = 1,
            AssigneeId = 2,
            Priority = 3,
            RequestedQuantity = 5,
            UnitId = 2, // Thùng (1 Thùng = 24 Cái)
            AllowMultipleExecutions = false,
            Description = "Kiểm tra thành phẩm lô đầu"
        }, "tester");

        Assert.Equal("YCKT00001", created.RequestNo);
        Assert.Equal("LSX0070", created.ProductionOrderNo);
        Assert.Equal("SP-001", created.ProductCode);
        Assert.Equal("Xi măng", created.ProductName);
        Assert.Equal("LOT-2026-01", created.LotNo);
        Assert.Equal("Thùng", created.UnitName);
        Assert.Equal("Cái", created.BaseUnitName);
        Assert.Equal(24m, created.ConversionRate);
        Assert.Equal("*", created.ConversionFormula);
        Assert.Equal(120m, created.ConvertedQuantity);
        Assert.Contains("LSX0070", created.References);
        Assert.Contains("TKSX00448", created.References);
    }

    [Fact]
    public async Task CreateAsync_PostProductionOperation_RequiresOperationAndPopulatesOperationName()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);

        var service = new QualityInspectionRequestService(scope.Context, scope.Mapper);

        await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync(new QualityInspectionRequestSaveRequest
        {
            RequestDate = DateTime.Today,
            InspectionDueDate = DateTime.Today,
            InspectionPurpose = 1,
            InspectionObject = 2, // Công đoạn
            ProductionOrderId = 10,
            RequesterId = 1,
            AssigneeId = 2,
            RequestedQuantity = 10
        }, "tester"));

        var created = await service.CreateAsync(new QualityInspectionRequestSaveRequest
        {
            RequestDate = DateTime.Today,
            InspectionDueDate = DateTime.Today,
            InspectionPurpose = 1,
            InspectionObject = 2,
            ProductionOrderId = 10,
            ProductionOrderOperationId = 100,
            RequesterId = 1,
            AssigneeId = 2,
            RequestedQuantity = 10
        }, "tester");

        Assert.Equal("OP-01 · Lắp ráp", created.OperationName);
    }

    [Fact]
    public async Task CreateAsync_PostOutsourcing_ValidatesAndCreates()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);

        var service = new QualityInspectionRequestService(scope.Context, scope.Mapper);

        await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync(new QualityInspectionRequestSaveRequest
        {
            RequestDate = DateTime.Today,
            InspectionDueDate = DateTime.Today,
            InspectionPurpose = 2, // Sau gia công
            InspectionObject = 1,
            ProductId = 1
        }, "tester"));

        var created = await service.CreateAsync(new QualityInspectionRequestSaveRequest
        {
            RequestDate = DateTime.Today,
            InspectionDueDate = DateTime.Today,
            InspectionPurpose = 2,
            InspectionObject = 1,
            OutsourcingOrderNo = "ĐTGC00015",
            OutsourcingSupplierName = "Công ty Gia công ABC",
            ProductId = 1,
            RequesterId = 1,
            AssigneeId = 2,
            RequestedQuantity = 100
        }, "tester");

        Assert.Equal("ĐTGC00015", created.OutsourcingOrderNo);
        Assert.Contains("ĐTGC00015", created.References);
    }

    [Fact]
    public async Task CreateExecutionAsync_EnforcesSingleVsMultipleExecutions_AndSeedsPlanItems()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);

        scope.Context.InspectionPlans.Add(new InspectionPlan
        {
            Id = 50,
            CreatedBy = "tester",
            PlanCode = "KH-01",
            PlanName = "Kế hoạch KT thành phẩm",
            ProductId = 1,
            RoutingId = 1,
            QualitySpecificationId = 1,
            InspectionType = 4,
            Version = "1.0",
            Status = 4
        });
        scope.Context.InspectionItems.Add(new InspectionItem
        {
            Id = 501,
            CreatedBy = "tester",
            InspectionPlanId = 50,
            QualitySpecificationItemId = 1,
            SequenceNo = 1,
            InspectionMethod = "Đo kích thước",
            SampleSize = 5,
            Frequency = "PerLot",
            IsRequired = true
        });
        await scope.Context.SaveChangesAsync();

        var service = new QualityInspectionRequestService(scope.Context, scope.Mapper);

        var singleReq = await service.CreateAsync(new QualityInspectionRequestSaveRequest
        {
            RequestDate = DateTime.Today,
            InspectionDueDate = DateTime.Today,
            InspectionPurpose = 1,
            InspectionObject = 1,
            ProductionOrderId = 10,
            RequesterId = 1,
            AssigneeId = 2,
            RequestedQuantity = 50,
            AllowMultipleExecutions = false
        }, "tester");

        var firstExec = await service.CreateExecutionAsync(singleReq.Id, new CreateExecutionFromInspectionRequestDto
        {
            InspectionPlanId = 50,
            Status = 2 // InProgress -> should suggest InProgress (2) for request
        }, "tester");

        Assert.Equal("EXEC_01", firstExec.Execution.ExecutionNo);
        Assert.Equal(2, firstExec.SuggestedRequestStatus);

        var seededResults = scope.Context.InspectionResults.Where(r => r.InspectionExecutionId == firstExec.Execution.Id).ToList();
        Assert.Single(seededResults);
        Assert.Equal(501UL, seededResults[0].InspectionItemId);

        // Second execution on single-mode request must fail
        await Assert.ThrowsAsync<BusinessException>(() =>
            service.CreateExecutionAsync(singleReq.Id, new CreateExecutionFromInspectionRequestDto(), "tester"));

        // Multi-mode request allows multiple executions
        var multiReq = await service.CreateAsync(new QualityInspectionRequestSaveRequest
        {
            RequestDate = DateTime.Today,
            InspectionDueDate = DateTime.Today,
            InspectionPurpose = 1,
            InspectionObject = 1,
            ProductionOrderId = 10,
            RequesterId = 1,
            AssigneeId = 2,
            RequestedQuantity = 50,
            AllowMultipleExecutions = true
        }, "tester");

        var execA = await service.CreateExecutionAsync(multiReq.Id, new CreateExecutionFromInspectionRequestDto(), "tester");
        var execB = await service.CreateExecutionAsync(multiReq.Id, new CreateExecutionFromInspectionRequestDto(), "tester");
        Assert.NotEqual(execA.Execution.ExecutionNo, execB.Execution.ExecutionNo);
    }

    [Fact]
    public void EvaluateSuggestedStatus_FollowsAmisStatusRules()
    {
        // Pending request + InProgress execution -> suggest InProgress (2)
        var (s1, _) = QualityInspectionRequestService.EvaluateSuggestedStatus(1, new[]
        {
            new InspectionExecution { Status = 2 }
        });
        Assert.Equal(2, s1);

        // InProgress request + Passed execution and no pending/inProgress -> suggest Completed (3)
        var (s2, _) = QualityInspectionRequestService.EvaluateSuggestedStatus(2, new[]
        {
            new InspectionExecution { Status = 3 },
            new InspectionExecution { Status = 6 } // Cancelled ignored
        });
        Assert.Equal(3, s2);

        // Completed + Pending still open -> stay InProgress (no Completed suggestion)
        var (s3, _) = QualityInspectionRequestService.EvaluateSuggestedStatus(2, new[]
        {
            new InspectionExecution { Status = 3 },
            new InspectionExecution { Status = 1 }
        });
        Assert.Null(s3);

        // Cancelled request -> never auto-suggest
        var (s4, _) = QualityInspectionRequestService.EvaluateSuggestedStatus(4, new[]
        {
            new InspectionExecution { Status = 3 }
        });
        Assert.Null(s4);
    }

    [Fact]
    public async Task DeleteAsync_BlocksWhenActiveExecutionsExist_AndDeletesWhenEmpty()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);

        var service = new QualityInspectionRequestService(scope.Context, scope.Mapper);
        var req = await service.CreateAsync(new QualityInspectionRequestSaveRequest
        {
            RequestDate = DateTime.Today,
            InspectionDueDate = DateTime.Today,
            InspectionPurpose = 1,
            InspectionObject = 1,
            ProductionOrderId = 10,
            RequesterId = 1,
            AssigneeId = 2,
            RequestedQuantity = 20
        }, "tester");

        await service.CreateExecutionAsync(req.Id, new CreateExecutionFromInspectionRequestDto(), "tester");

        await Assert.ThrowsAsync<BusinessException>(() => service.DeleteAsync(req.Id));

        var req2 = await service.CreateAsync(new QualityInspectionRequestSaveRequest
        {
            RequestDate = DateTime.Today,
            InspectionDueDate = DateTime.Today,
            InspectionPurpose = 1,
            InspectionObject = 1,
            ProductionOrderId = 10,
            RequesterId = 1,
            AssigneeId = 2,
            RequestedQuantity = 10
        }, "tester");

        Assert.True(await service.DeleteAsync(req2.Id));
        Assert.Null(await service.GetByIdAsync(req2.Id));
    }

    [Fact]
    public async Task ExportExcelAsync_ProducesReadableTwoSheetWorkbook()
    {
        using var scope = new TestScope();
        await SeedMasterDataAsync(scope);

        var service = new QualityInspectionRequestService(scope.Context, scope.Mapper);
        var req = await service.CreateAsync(new QualityInspectionRequestSaveRequest
        {
            RequestDate = new DateTime(2026, 12, 1),
            InspectionDueDate = new DateTime(2026, 12, 3),
            InspectionPurpose = 1,
            InspectionObject = 1,
            ProductionOrderId = 10,
            RequesterId = 1,
            AssigneeId = 2,
            RequestedQuantity = 2,
            UnitId = 2
        }, "tester");

        await service.CreateExecutionAsync(req.Id, new CreateExecutionFromInspectionRequestDto
        {
            Status = 3
        }, "tester");

        var bytes = await service.ExportExcelAsync();
        Assert.True(bytes.Length > 0);

        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);

        Assert.Equal(2, wb.Worksheets.Count);
        var wsReq = wb.Worksheet("Yêu cầu KTCL");
        Assert.Equal("Số phiếu YC", wsReq.Cell(1, 2).GetString());
        Assert.Equal(req.RequestNo, wsReq.Cell(2, 2).GetString());
        Assert.Equal(48d, wsReq.Cell(2, 16).GetDouble()); // 2 * 24

        var wsExec = wb.Worksheet("Phiếu KT liên kết");
        Assert.Equal(req.RequestNo, wsExec.Cell(2, 1).GetString());
        Assert.Equal("EXEC_01", wsExec.Cell(2, 2).GetString());
        Assert.Equal("Đạt", wsExec.Cell(2, 8).GetString());

        var (detailBytes, detailNo) = await service.ExportDetailExcelAsync(req.Id);
        Assert.Equal(req.RequestNo, detailNo);
        Assert.True(detailBytes.Length > 0);
    }

    private static async Task SeedMasterDataAsync(TestScope scope)
    {
        scope.Context.Units.AddRange(
            new Unit { Id = 1, CreatedBy = "seed", UnitCode = "CAI", UnitName = "Cái", Symbol = "Cái", IsActive = true },
            new Unit { Id = 2, CreatedBy = "seed", UnitCode = "THUNG", UnitName = "Thùng", Symbol = "Thùng", IsActive = true });

        scope.Context.UnitConversions.Add(new UnitConversion
        {
            Id = 1,
            CreatedBy = "seed",
            FromUnitId = 2,
            ToUnitId = 1,
            FormulaType = 1,
            MultiplyValue = 24m,
            IsActive = true
        });

        scope.Context.Products.Add(new Product
        {
            Id = 1,
            CreatedBy = "seed",
            ProductCode = "SP-001",
            ProductName = "Xi măng",
            DefaultUnitId = 1,
            Status = 1
        });

        scope.Context.ProductionOrders.Add(new ProductionOrder
        {
            Id = 10,
            CreatedBy = "seed",
            OrderNo = "LSX0070",
            ProductId = 1,
            UnitId = 1,
            PlannedQuantity = 100,
            CompletedQuantity = 50,
            PlannedEndDate = new DateTime(2026, 12, 10),
            BatchNo = "LOT-2026-01",
            Status = 3
        });

        scope.Context.ProductionOrderOperations.Add(new ProductionOrderOperation
        {
            Id = 100,
            CreatedBy = "seed",
            ProductionOrderId = 10,
            Sequence = 1,
            OperationCode = "OP-01",
            OperationName = "Lắp ráp",
            Status = 2
        });

        scope.Context.Employees.AddRange(
            new Employee { Id = 1, CreatedBy = "seed", EmployeeCode = "NV01", FullName = "Nguyễn Văn A" },
            new Employee { Id = 2, CreatedBy = "seed", EmployeeCode = "NV02", FullName = "Trần Thị B" });

        scope.Context.Departments.Add(new Department
        {
            Id = 1,
            CreatedBy = "seed",
            DepartmentCode = "PX1",
            DepartmentName = "Nhà máy sản xuất Hà Nội",
            IsActive = true
        });

        await scope.Context.SaveChangesAsync();
    }
}
