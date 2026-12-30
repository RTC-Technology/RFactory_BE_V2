using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Product.DTOs;
using RFactory.Application.Modules.Product.Services;
using RFactory.Application.Modules.Production.DTOs;
using RFactory.Application.Modules.Production.Services;
using RFactory.Infrastructure.Entities;
using Xunit;

namespace RFactory.Tests;

public class RoutingMachineTests
{
    [Fact]
    public async Task ProductService_And_RoutingOperationService_PersistAndHydrateMachine()
    {
        using var scope = new TestScope();
        await SeedAsync(scope);

        var prodSvc = new ProductService(
            scope.Repo<Product>(),
            scope.Repo<Bom>(),
            scope.Repo<BomDetail>(),
            scope.Repo<BomProduct>(),
            scope.Repo<Routing>(),
            scope.Repo<RoutingOperation>(),
            scope.Repo<RoutingProduct>(),
            scope.Repo<Machine>(),
            scope.UnitOfWork,
            scope.Mapper);

        var routingOpSvc = new RoutingOperationService(
            scope.Repo<RoutingOperation>(),
            scope.Repo<Machine>(),
            scope.Mapper);

        // Reject missing machine on Product create
        var badRes = await prodSvc.CreateAsync(new ProductRequest
        {
            ProductCode = "SP-BAD",
            ProductName = "Bad Product",
            DefaultUnitId = 1,
            Status = 1,
            Routings = new List<RoutingRequest>
            {
                new()
                {
                    RoutingCode = "RT-BAD",
                    RoutingName = "Routing Bad",
                    Version = "v1",
                    IsActive = true,
                    RoutingOperations = new List<RoutingOperationRequest>
                    {
                        new() { Sequence = 1, RoutingOperationCode = "CD01", RoutingOperationName = "Cắt", MachineId = 999 },
                    },
                },
            },
        });
        Assert.False(badRes.Succeeded);

        // Create product with 2 operations: op 1 assigned to Machine 10, op 2 unassigned (0 -> normalized to null)
        var created = await prodSvc.CreateAsync(new ProductRequest
        {
            ProductCode = "SP-RT-01",
            ProductName = "Trục thép CNC",
            DefaultUnitId = 1,
            Status = 1,
            Routings = new List<RoutingRequest>
            {
                new()
                {
                    RoutingCode = "RT-01",
                    RoutingName = "Routing 01",
                    Version = "V1",
                    IsActive = true,
                    RoutingOperations = new List<RoutingOperationRequest>
                    {
                        new() { Sequence = 1, RoutingOperationCode = "CD-CNC", RoutingOperationName = "Tiện thô", MachineId = 10 },
                        new() { Sequence = 2, RoutingOperationCode = "CD-QC", RoutingOperationName = "Kiểm tra kích thước", MachineId = 0, IsFinishOperation = true },
                    },
                },
            },
        });
        Assert.True(created.Succeeded);

        var allOps = await routingOpSvc.GetAllAsync();
        Assert.Equal(2, allOps.Count);

        var cncOp = allOps.Single(o => o.RoutingOperationCode == "CD-CNC");
        Assert.Equal((ulong?)10, cncOp.MachineId);
        Assert.Equal("MC-CNC-01", cncOp.MachineCode);
        Assert.Equal("Máy tiện CNC 01", cncOp.MachineName);

        var qcOp = allOps.Single(o => o.RoutingOperationCode == "CD-QC");
        Assert.Null(qcOp.MachineId);
        Assert.Null(qcOp.MachineName);

        // Update operation via RoutingOperationService to assign Machine 11
        var updatedOp = await routingOpSvc.UpdateAsync(qcOp.Id, new RoutingOperationRequest
        {
            RoutingId = qcOp.RoutingId,
            Sequence = 2,
            RoutingOperationCode = "CD-QC",
            RoutingOperationName = "Kiểm tra đo 3D",
            MachineId = 11,
            IsFinishOperation = true,
        });
        Assert.True(updatedOp.Succeeded);
        Assert.Equal((ulong?)11, updatedOp.Data!.MachineId);
        Assert.Equal("Máy đo CMM", updatedOp.Data.MachineName);

        // Reject unknown MachineId on standalone RoutingOperationService update
        var badOp = await routingOpSvc.UpdateAsync(qcOp.Id, new RoutingOperationRequest
        {
            RoutingId = qcOp.RoutingId,
            Sequence = 2,
            RoutingOperationCode = "CD-QC",
            RoutingOperationName = "Invalid",
            MachineId = 888,
        });
        Assert.False(badOp.Succeeded);
    }

    [Fact]
    public async Task ProductionOrderService_PreviewAndCreate_PropagateMachineFromRouting()
    {
        using var scope = new TestScope();
        await SeedAsync(scope);

        var prodSvc = new ProductService(
            scope.Repo<Product>(),
            scope.Repo<Bom>(),
            scope.Repo<BomDetail>(),
            scope.Repo<BomProduct>(),
            scope.Repo<Routing>(),
            scope.Repo<RoutingOperation>(),
            scope.Repo<RoutingProduct>(),
            scope.Repo<Machine>(),
            scope.UnitOfWork,
            scope.Mapper);

        var prodRes = await prodSvc.CreateAsync(new ProductRequest
        {
            ProductCode = "SP-RT-02",
            ProductName = "Vỏ hộp số",
            DefaultUnitId = 1,
            Status = 1,
            Routings = new List<RoutingRequest>
            {
                new()
                {
                    RoutingCode = "RT-02",
                    RoutingName = "Routing 02",
                    Version = "V1",
                    IsActive = true,
                    RoutingOperations = new List<RoutingOperationRequest>
                    {
                        new() { Sequence = 1, RoutingOperationCode = "OP01", RoutingOperationName = "Phay", MachineId = 10 },
                        new() { Sequence = 2, RoutingOperationCode = "OP02", RoutingOperationName = "Đo kiểm", MachineId = 11, IsFinishOperation = true },
                    },
                },
            },
        });
        Assert.True(prodRes.Succeeded);
        var routing = await scope.Context.Routings.FirstAsync(r => r.ProductId == (long)prodRes.Data!.Id);

        var poSvc = new ProductionOrderService(scope.Context, scope.Mapper);

        var preview = await poSvc.PreviewRoutingOperationsAsync(routing.Id);
        Assert.Equal(2, preview.Count);
        Assert.Equal((ulong?)10, preview[0].MachineId);
        Assert.Equal("Máy tiện CNC 01", preview[0].MachineName);
        Assert.Equal((ulong?)11, preview[1].MachineId);
        Assert.Equal("Máy đo CMM", preview[1].MachineName);

        var po = await poSvc.CreateAsync(new ProductionOrderCreateRequest
        {
            OrderNo = "LSX-RT-01",
            ProductId = prodRes.Data!.Id,
            UnitId = 1,
            RoutingId = routing.Id,
            PlannedQuantity = 25m,
        }, "tester");

        Assert.Equal(2, po.Operations.Count);
        Assert.Equal((ulong?)10, po.Operations[0].MachineId);
        Assert.Equal("Máy tiện CNC 01", po.Operations[0].MachineName);
        Assert.Equal((ulong?)11, po.Operations[1].MachineId);
        Assert.Equal("Máy đo CMM", po.Operations[1].MachineName);
    }

    [Fact]
    public async Task EdgeCases_SoftDeletedMachineRejected_ProductUpdateClearsMachine_And_OrderSyncsMachineName()
    {
        using var scope = new TestScope();
        await SeedAsync(scope);
        scope.Context.Machines.Add(new Machine
        {
            Id = 12,
            MachineCode = "MC-DEL",
            MachineName = "Deleted Machine",
            IsDeleted = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });
        await scope.Context.SaveChangesAsync();

        var prodSvc = new ProductService(
            scope.Repo<Product>(),
            scope.Repo<Bom>(),
            scope.Repo<BomDetail>(),
            scope.Repo<BomProduct>(),
            scope.Repo<Routing>(),
            scope.Repo<RoutingOperation>(),
            scope.Repo<RoutingProduct>(),
            scope.Repo<Machine>(),
            scope.UnitOfWork,
            scope.Mapper);

        // Assigning soft-deleted machine 12 fails cleanly
        var deletedMachineAttempt = await prodSvc.CreateAsync(new ProductRequest
        {
            ProductCode = "SP-RT-EDGE",
            ProductName = "Edge Product",
            DefaultUnitId = 1,
            Status = 1,
            Routings = new List<RoutingRequest>
            {
                new()
                {
                    RoutingCode = "RT-DEL",
                    RoutingName = "Routing Deleted",
                    Version = "V1",
                    IsActive = true,
                    RoutingOperations = new List<RoutingOperationRequest>
                    {
                        new() { Sequence = 1, RoutingOperationCode = "OP01", RoutingOperationName = "Mài", MachineId = 12 },
                    },
                },
            },
        });
        Assert.False(deletedMachineAttempt.Succeeded);

        // Create valid product with Machine 10, then update via ProductService.UpdateAsync to reassign -> Machine 11 and clear -> null
        var created = await prodSvc.CreateAsync(new ProductRequest
        {
            ProductCode = "SP-RT-EDGE",
            ProductName = "Edge Product",
            DefaultUnitId = 1,
            Status = 1,
            Routings = new List<RoutingRequest>
            {
                new()
                {
                    RoutingCode = "RT-EDGE",
                    RoutingName = "Routing Edge",
                    Version = "V1",
                    IsActive = true,
                    RoutingOperations = new List<RoutingOperationRequest>
                    {
                        new() { Sequence = 1, RoutingOperationCode = "OP01", RoutingOperationName = "Tiện", MachineId = 10 },
                    },
                },
            },
        });
        Assert.True(created.Succeeded);
        var routing = await scope.Context.Routings.AsNoTracking().FirstAsync(r => r.ProductId == (long)created.Data!.Id);
        var op = await scope.Context.RoutingOperations.AsNoTracking().FirstAsync(o => o.RoutingId == routing.Id);
        scope.Context.ChangeTracker.Clear();

        var upd = await prodSvc.UpdateAsync(created.Data!.Id, new ProductRequest
        {
            ProductCode = "SP-RT-EDGE",
            ProductName = "Edge Product",
            DefaultUnitId = 1,
            Status = 1,
            Routings = new List<RoutingRequest>
            {
                new()
                {
                    Id = routing.Id,
                    ProductId = (long)created.Data!.Id,
                    RoutingCode = "RT-EDGE",
                    RoutingName = "Routing Edge",
                    Version = "V1",
                    IsActive = true,
                    RoutingOperations = new List<RoutingOperationRequest>
                    {
                        new() { Id = op.Id, RoutingId = routing.Id, Sequence = 1, RoutingOperationCode = "OP01", RoutingOperationName = "Tiện", MachineId = null },
                    },
                },
            },
        });
        Assert.True(upd.Succeeded);
        var reloadedOp = await scope.Context.RoutingOperations.AsNoTracking().FirstAsync(o => o.Id == op.Id);
        Assert.Null(reloadedOp.MachineId);

        // Explicit ProductionOrder Operations sync MachineName from DB when MachineId changes or is cleared
        var poSvc = new ProductionOrderService(scope.Context, scope.Mapper);
        var po = await poSvc.CreateAsync(new ProductionOrderCreateRequest
        {
            OrderNo = "LSX-EDGE-M",
            ProductId = created.Data.Id,
            UnitId = 1,
            PlannedQuantity = 10m,
            Operations = new List<ProductionOrderOperationInputDto>
            {
                new() { Sequence = 1, OperationCode = "OP01", OperationName = "Đo", MachineId = 11, MachineName = null },
            },
        }, "tester");
        Assert.Equal("Máy đo CMM", po.Operations[0].MachineName);

        var updatedPo = await poSvc.UpdateAsync(po.Id, new ProductionOrderUpdateRequest
        {
            ProductId = created.Data.Id,
            PlannedQuantity = 10m,
            Priority = 2,
            Operations = new List<ProductionOrderOperationInputDto>
            {
                new() { Id = po.Operations[0].Id, Sequence = 1, OperationCode = "OP01", OperationName = "Tiện", MachineId = 10, MachineName = "Stale Name" },
            },
        }, "tester");
        Assert.Equal((ulong?)10, updatedPo.Operations[0].MachineId);
        Assert.Equal("Máy tiện CNC 01", updatedPo.Operations[0].MachineName);

        // Clearing MachineId on update clears MachineName too
        var clearedPo = await poSvc.UpdateAsync(po.Id, new ProductionOrderUpdateRequest
        {
            ProductId = created.Data.Id,
            PlannedQuantity = 10m,
            Priority = 2,
            Operations = new List<ProductionOrderOperationInputDto>
            {
                new() { Id = po.Operations[0].Id, Sequence = 1, OperationCode = "OP01", OperationName = "Thủ công", MachineId = null, MachineName = "Máy tiện CNC 01" },
            },
        }, "tester");
        Assert.Null(clearedPo.Operations[0].MachineId);
        Assert.Null(clearedPo.Operations[0].MachineName);
    }

    private static async Task SeedAsync(TestScope scope)
    {
        scope.Context.Units.Add(new Unit
        {
            Id = 1,
            UnitCode = "PCS",
            UnitName = "Cái",
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = "seed",
        });

        scope.Context.Machines.AddRange(
            new Machine
            {
                Id = 10,
                MachineCode = "MC-CNC-01",
                MachineName = "Máy tiện CNC 01",
                Status = 1,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = "seed",
            },
            new Machine
            {
                Id = 11,
                MachineCode = "MC-CMM-01",
                MachineName = "Máy đo CMM",
                Status = 1,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = "seed",
            });

        await scope.Context.SaveChangesAsync();
    }
}
