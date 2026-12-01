using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using ClosedXML.Excel;
using RFactory.Application.Modules.Quality.DTOs;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Infrastructure.Entities;
using Xunit;

namespace RFactory.Tests;

public class InspectionExecutionServiceTests
{
    [Fact]
    public async Task CreateAndUpdate_RespectsAllowMultipleAndReturnsSuggestedStatus()
    {
        using var scope = new TestScope();

        scope.Context.QualityInspectionRequests.Add(new QualityInspectionRequest
        {
            Id = 1,
            CreatedBy = "seed",
            RequestNo = "YCKT00001",
            RequestDate = DateTime.Today,
            InspectionDueDate = DateTime.Today,
            Status = 1,
            InspectionPurpose = 1,
            InspectionObject = 1,
            ProductId = 1,
            AllowMultipleExecutions = false
        });
        await scope.Context.SaveChangesAsync();

        var service = new InspectionExecutionService(
            scope.Repo<InspectionExecution>(),
            scope.Repo<InspectionResult>(),
            scope.Repo<QualityInspectionRequest>(),
            scope.Context,
            scope.UnitOfWork,
            scope.Mapper);

        var created = await service.CreateAsync(new InspectionExecutionRequest
        {
            ExecutionNo = "EXEC_01",
            InspectionRequestId = 1,
            ProductId = 1,
            InspectionType = 4,
            Status = 2 // InProgress
        });

        Assert.True(created.Succeeded);
        Assert.Equal("YCKT00001", created.Data!.InspectionRequestNo);
        Assert.Equal(2, created.Data.SuggestedRequestStatus);

        // Second execution blocked when AllowMultipleExecutions = false
        var duplicate = await service.CreateAsync(new InspectionExecutionRequest
        {
            ExecutionNo = "EXEC_02",
            InspectionRequestId = 1,
            ProductId = 1,
            InspectionType = 4,
            Status = 1
        });
        Assert.False(duplicate.Succeeded);

        // Updating execution to Passed suggests Completed (3)
        var updated = await service.UpdateAsync(created.Data.Id, new InspectionExecutionRequest
        {
            ExecutionNo = "EXEC_01",
            InspectionRequestId = 1,
            ProductId = 1,
            InspectionType = 4,
            Status = 3 // Passed
        });

        Assert.True(updated.Succeeded);
        Assert.Equal(3, updated.Data!.SuggestedRequestStatus);
    }

    [Fact]
    public async Task ExportExcelAsync_ExportsExecutionsAndResultsWithResolvedLabels()
    {
        using var scope = new TestScope();

        scope.Context.Products.Add(new Product { Id = 1, CreatedBy = "seed", ProductCode = "SP-99", ProductName = "Sản phẩm thử" });
        scope.Context.ProductionOrders.Add(new ProductionOrder { Id = 2, CreatedBy = "seed", OrderNo = "LSX-99", ProductId = 1, Status = 3 });
        scope.Context.Employees.Add(new Employee { Id = 3, CreatedBy = "seed", EmployeeCode = "QC01", FullName = "Kiểm tra viên" });
        scope.Context.InspectionPlans.Add(new InspectionPlan { Id = 4, CreatedBy = "seed", PlanCode = "KH-99", PlanName = "Kế hoạch 99", ProductId = 1, RoutingId = 1, QualitySpecificationId = 1, InspectionType = 4, Version = "1.0", Status = 4 });
        scope.Context.InspectionItems.Add(new InspectionItem { Id = 5, CreatedBy = "seed", InspectionPlanId = 4, QualitySpecificationItemId = 1, SequenceNo = 1, InspectionMethod = "Kiểm tra ngoại quan", Frequency = "Lot", IsRequired = true });
        scope.Context.Defects.Add(new Defect { Id = 6, CreatedBy = "seed", DefectCode = "ERR-01", DefectName = "Trầy xước", IsActive = true });
        scope.Context.QualityInspectionRequests.Add(new QualityInspectionRequest { Id = 7, CreatedBy = "seed", RequestNo = "YCKT00099", RequestDate = DateTime.Today, InspectionDueDate = DateTime.Today, Status = 2 });
        await scope.Context.SaveChangesAsync();

        var service = new InspectionExecutionService(
            scope.Repo<InspectionExecution>(),
            scope.Repo<InspectionResult>(),
            scope.Repo<QualityInspectionRequest>(),
            scope.Context,
            scope.UnitOfWork,
            scope.Mapper);

        var res = await service.CreateAsync(new InspectionExecutionRequest
        {
            ExecutionNo = "EXEC_99",
            InspectionRequestId = 7,
            InspectionPlanId = 4,
            ProductionOrderId = 2,
            ProductId = 1,
            InspectionType = 4,
            Status = 4, // Failed
            SampleSize = 10,
            InspectorId = 3,
            InspectionResults = new List<InspectionResultRequest>
            {
                new()
                {
                    InspectionItemId = 5,
                    SampleNo = 1,
                    ActualValue = "Xước nhẹ",
                    Result = 3,
                    DefectId = 6,
                    InspectorId = 3
                }
            }
        });
        Assert.True(res.Succeeded);

        var bytes = await service.ExportExcelAsync();
        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);

        Assert.Equal(2, wb.Worksheets.Count);
        var wsExec = wb.Worksheet("Phiếu kiểm tra");
        Assert.Equal("EXEC_99", wsExec.Cell(2, 2).GetString());
        Assert.Equal("YCKT00099", wsExec.Cell(2, 3).GetString());
        Assert.Equal("LSX-99", wsExec.Cell(2, 5).GetString());
        Assert.Equal("SP-99", wsExec.Cell(2, 6).GetString());
        Assert.Equal("Không đạt", wsExec.Cell(2, 15).GetString());

        var wsRes = wb.Worksheet("Kết quả kiểm tra");
        Assert.Equal("EXEC_99", wsRes.Cell(2, 1).GetString());
        Assert.Equal("1. Kiểm tra ngoại quan", wsRes.Cell(2, 2).GetString());
        Assert.Equal("ERR-01 - Trầy xước", wsRes.Cell(2, 8).GetString());
    }
}
