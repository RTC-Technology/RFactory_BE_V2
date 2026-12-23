using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Application.Modules.Disassembly.DTOs;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Infrastructure.Data;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Exceptions;

namespace RFactory.Application.Modules.Disassembly.Services;

public class DisassemblyOrderService : IDisassemblyOrderService
{
    private readonly RFactoryContext _context;
    private readonly IDisassemblyBomService _bomService;

    public DisassemblyOrderService(RFactoryContext context, IDisassemblyBomService bomService)
    {
        _context = context;
        _bomService = bomService;
    }

    public async Task<List<DisassemblyOrderDto>> GetAllAsync(DisassemblyOrderFilterDto? filter = null, CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(filter, includeStatus: true);
        var orders = await query
            .Include(o => o.SourceItems)
            .Include(o => o.RecoveredItems)
            .Include(o => o.Operations)
            .Include(o => o.StatisticTickets)
            .OrderByDescending(o => o.OrderDate)
            .ThenByDescending(o => o.Id)
            .ToListAsync(ct);

        var dtos = await HydrateDtosAsync(orders, ct);

        if (!string.IsNullOrWhiteSpace(filter?.Keyword))
        {
            var kw = filter.Keyword.Trim().ToLowerInvariant();
            dtos = dtos.Where(d =>
                    d.OrderNo.ToLowerInvariant().Contains(kw) ||
                    (d.FactoryName?.ToLowerInvariant().Contains(kw) ?? false) ||
                    d.SourceItems.Any(s =>
                        (s.SourceProductCode?.ToLowerInvariant().Contains(kw) ?? false) ||
                        (s.SourceProductName?.ToLowerInvariant().Contains(kw) ?? false) ||
                        (s.SourceDocNo?.ToLowerInvariant().Contains(kw) ?? false)))
                .ToList();
        }

        return dtos;
    }

    public async Task<DisassemblyOrderStatusCountsDto> GetStatusCountsAsync(DisassemblyOrderFilterDto? filter = null, CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(filter, includeStatus: false);
        var grouped = await query.GroupBy(o => o.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var dict = grouped.ToDictionary(x => x.Status, x => x.Count);
        return new DisassemblyOrderStatusCountsDto
        {
            All = grouped.Sum(x => x.Count),
            NotStarted = dict.GetValueOrDefault(1),
            InProgress = dict.GetValueOrDefault(2),
            Completed = dict.GetValueOrDefault(3),
            Paused = dict.GetValueOrDefault(4),
            Cancelled = dict.GetValueOrDefault(5),
        };
    }

    public async Task<DisassemblyOrderDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var order = await _context.DisassemblyOrders
            .AsNoTracking()
            .Include(o => o.SourceItems)
            .Include(o => o.RecoveredItems)
            .Include(o => o.Operations)
            .Include(o => o.StatisticTickets).ThenInclude(t => t.Lines)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null) return null;
        return (await HydrateDtosAsync(new List<DisassemblyOrder> { order }, ct)).First();
    }

    public async Task<string> GetNextOrderNoAsync(CancellationToken ct = default)
    {
        var existing = await _context.DisassemblyOrders
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(o => o.OrderNo)
            .ToListAsync(ct);

        var maxNum = 0;
        var rx = new Regex(@"^LTD(\d+)$", RegexOptions.IgnoreCase);
        foreach (var no in existing)
        {
            var m = rx.Match(no ?? string.Empty);
            if (m.Success && int.TryParse(m.Groups[1].Value, out var n) && n > maxNum)
            {
                maxNum = n;
            }
        }

        return $"LTD{(maxNum + 1):D5}";
    }

    public async Task<List<DisassemblySourceDemandLineDto>> GetSourceDemandsAsync(
        string sourceType,
        List<ulong> sourceIds,
        CancellationToken ct = default)
    {
        var ids = (sourceIds ?? new List<ulong>()).Where(x => x > 0).Distinct().ToList();
        if (ids.Count == 0) return new List<DisassemblySourceDemandLineDto>();

        var type = (sourceType ?? "MANUAL").Trim().ToUpperInvariant();
        var results = new List<DisassemblySourceDemandLineDto>();

        if (type == "SALES_ORDER")
        {
            var orders = await _context.SalesOrders.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
            var items = await _context.SalesOrderItems.AsNoTracking().Where(i => ids.Contains(i.SalesOrderId)).ToListAsync(ct);
            foreach (var it in items)
            {
                var rem = Math.Max(0m, it.OrderedQuantity - it.DeliveredQuantity - it.CancelledQuantity);
                if (rem <= 0) continue;
                orders.TryGetValue(it.SalesOrderId, out var so);
                results.Add(new DisassemblySourceDemandLineDto
                {
                    SourceDocType = "SALES_ORDER",
                    SourceDocId = it.SalesOrderId,
                    SourceDocNo = so?.OrderNo ?? $"SO-{it.SalesOrderId}",
                    RecoveredProductId = it.ProductId,
                    UnitId = it.UnitId,
                    DemandQty = rem,
                    DueDate = it.ExpectedDeliveryDate ?? so?.ExpectedDeliveryDate,
                });
            }
        }
        else if (type == "MASTER_PLAN")
        {
            var plans = await _context.MasterProductionPlans.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
            var items = await _context.MasterProductionPlanItems.AsNoTracking().Where(i => ids.Contains(i.MasterPlanId)).ToListAsync(ct);
            foreach (var it in items)
            {
                var qty = it.RemainingQuantity > 0 ? it.RemainingQuantity : it.PlannedQuantity;
                if (qty <= 0) continue;
                plans.TryGetValue(it.MasterPlanId, out var mpp);
                results.Add(new DisassemblySourceDemandLineDto
                {
                    SourceDocType = "MASTER_PLAN",
                    SourceDocId = it.MasterPlanId,
                    SourceDocNo = mpp?.PlanCode ?? $"MPP-{it.MasterPlanId}",
                    RecoveredProductId = it.ProductId,
                    UnitId = it.UnitId,
                    DemandQty = qty,
                    DueDate = mpp?.ToDate,
                });
            }
        }
        else if (type == "PRODUCTION_ORDER")
        {
            var mos = await _context.ProductionOrders.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
            var mats = await _context.ProductionOrderMaterials.AsNoTracking().Where(m => ids.Contains(m.ProductionOrderId)).ToListAsync(ct);
            foreach (var m in mats)
            {
                var qty = Math.Max(0m, m.RequiredQuantity - m.IssuedQuantity);
                if (qty <= 0) qty = m.RequiredQuantity;
                if (qty <= 0) continue;
                mos.TryGetValue(m.ProductionOrderId, out var mo);
                results.Add(new DisassemblySourceDemandLineDto
                {
                    SourceDocType = "PRODUCTION_ORDER",
                    SourceDocId = m.ProductionOrderId,
                    SourceDocNo = mo?.OrderNo ?? $"MO-{m.ProductionOrderId}",
                    RecoveredProductId = m.ProductId,
                    UnitId = m.UnitId,
                    DemandQty = qty,
                    DueDate = mo?.PlannedEndDate,
                });
            }
        }

        if (results.Count == 0) return results;

        var prodIds = results.Select(r => r.RecoveredProductId).Distinct().ToList();
        var unitIds = results.Where(r => r.UnitId.HasValue).Select(r => r.UnitId!.Value).Distinct().ToList();
        var prods = await _context.Products.AsNoTracking().Where(p => prodIds.Contains(p.Id))
            .Select(p => new { p.Id, p.ProductCode, p.ProductName }).ToDictionaryAsync(p => p.Id, ct);
        var units = await _context.Units.AsNoTracking().Where(u => unitIds.Contains(u.Id))
            .Select(u => new { u.Id, u.UnitName }).ToDictionaryAsync(u => u.Id, ct);

        foreach (var r in results)
        {
            prods.TryGetValue(r.RecoveredProductId, out var pr);
            units.TryGetValue(r.UnitId ?? 0, out var u);
            r.RecoveredProductCode = pr?.ProductCode;
            r.RecoveredProductName = pr?.ProductName;
            r.UnitName = u?.UnitName;
            r.CandidateBoms = await _bomService.GetByRecoveredProductAsync(r.RecoveredProductId, ct);
        }

        return results;
    }

    public async Task<SaveDisassemblyOrderRequest> ComputeOrderFromDemandsAsync(
        string sourceType,
        List<ComputeOrderFromDemandLineRequest> lines,
        CancellationToken ct = default)
    {
        if (lines is null || lines.Count == 0)
        {
            throw new BusinessException("Vui lòng chọn ít nhất một dòng nhu cầu cần tháo dỡ.");
        }

        var bomIds = lines.Where(l => l.DisassemblyBomId > 0).Select(l => l.DisassemblyBomId).Distinct().ToList();
        var boms = await _context.DisassemblyBoms
            .AsNoTracking()
            .Include(b => b.Outputs)
            .Where(b => bomIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, ct);

        var computedSourceRows = new List<(ComputeOrderFromDemandLineRequest Line, DisassemblyBom Bom, decimal SourceQty)>();
        foreach (var line in lines)
        {
            if (line.RequestedRecoveredQty <= 0) continue;
            if (!boms.TryGetValue(line.DisassemblyBomId, out var bom))
            {
                throw new BusinessException($"Không tìm thấy BOM tháo dỡ #{line.DisassemblyBomId}.");
            }

            var matchOut = bom.Outputs.FirstOrDefault(o => !o.IsDeleted && o.RecoveredProductId == line.RecoveredProductId);
            if (matchOut is null)
            {
                throw new BusinessException($"BOM '{bom.BomCode}' không chứa thành phẩm thu hồi #{line.RecoveredProductId}.");
            }

            decimal neededSourceQty;
            if (bom.BomType == 2) // FixedQuantity
            {
                var factor = matchOut.FixedQuantity > 0 ? matchOut.FixedQuantity : 1m;
                neededSourceQty = Math.Round(line.RequestedRecoveredQty / factor, 4);
            }
            else // FixedPercentage
            {
                var lossFactor = Math.Max(0.0001m, 1m - (bom.LossRatePercent / 100m));
                var recFactor = Math.Max(0.0001m, matchOut.RecoveryRatePercent / 100m);
                neededSourceQty = Math.Round(line.RequestedRecoveredQty / (lossFactor * recFactor), 4);
            }

            computedSourceRows.Add((line, bom, neededSourceQty));
        }

        if (computedSourceRows.Count == 0)
        {
            throw new BusinessException("Phải có ít nhất một dòng nhu cầu có số lượng thu hồi lớn hơn 0.");
        }

        var groupedSources = computedSourceRows
            .GroupBy(x => new { x.Bom.Id, x.Bom.SourceProductId, x.Bom.SourceUnitId })
            .ToList();

        var sourceItems = new List<SaveDisassemblyOrderSourceItemRequest>();
        var totalDuration = 0;
        var sort = 1;
        foreach (var grp in groupedSources)
        {
            var first = grp.First();
            var docNos = string.Join(", ", grp.Select(g => g.Line.SourceDocNo).Distinct());
            // Sum SourceQty per distinct recovered co-product across docs, then take Max across co-products
            // because one disassembly batch produces all co-products simultaneously.
            var qty = grp
                .GroupBy(g => g.Line.RecoveredProductId)
                .Max(pg => pg.Sum(x => x.SourceQty));
            totalDuration += first.Bom.EstimatedDurationMinutes;

            sourceItems.Add(new SaveDisassemblyOrderSourceItemRequest
            {
                SourceDocType = sourceType.ToUpperInvariant(),
                SourceDocId = grp.Count() == 1 ? first.Line.SourceDocId : null,
                SourceDocNo = docNos,
                SourceProductId = grp.Key.SourceProductId,
                UnitId = grp.Key.SourceUnitId,
                BaseUnitId = grp.Key.SourceUnitId,
                ConversionRate = 1m,
                ConversionFormula = "*",
                SourceQty = qty,
                DisassemblyBomId = grp.Key.Id,
                RoutingId = first.Bom.RoutingId,
                SortOrder = sort++,
            });
        }

        var refs = computedSourceRows
            .Select(r => new DisassemblyReferenceDto
            {
                DocType = r.Line.SourceDocType,
                DocNo = r.Line.SourceDocNo,
                DocId = r.Line.SourceDocId,
            })
            .GroupBy(r => (r.DocType, r.DocNo))
            .Select(g => g.First())
            .ToList();

        var earliestDue = lines.Where(l => l.DueDate.HasValue).Select(l => l.DueDate!.Value).OrderBy(d => d).FirstOrDefault();

        return new SaveDisassemblyOrderRequest
        {
            OrderNo = await GetNextOrderNoAsync(ct),
            OrderDate = DateTime.UtcNow.Date,
            SourceType = sourceType.ToUpperInvariant(),
            DurationMinutes = totalDuration,
            DueDate = earliestDue == default ? null : earliestDue,
            Priority = 2,
            Status = 1,
            ApprovalStatus = 1,
            Description = $"Tháo dỡ theo {string.Join(", ", refs.Select(r => r.DocNo))}",
            References = refs,
            SourceItems = sourceItems,
        };
    }

    public async Task<DisassemblyOrderDto> CreateAsync(SaveDisassemblyOrderRequest request, string currentUser, CancellationToken ct = default)
    {
        await ValidateOrderRequestAsync(request, ct);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var orderNo = string.IsNullOrWhiteSpace(request.OrderNo) ? await GetNextOrderNoAsync(ct) : request.OrderNo.Trim();

        if (await _context.DisassemblyOrders.IgnoreQueryFilters().AnyAsync(o => o.OrderNo == orderNo, ct))
        {
            throw new BusinessException($"Số lệnh tháo dỡ '{orderNo}' đã tồn tại.");
        }

        var bomMap = await LoadBomMapAsync(request.SourceItems, ct);

        var order = new DisassemblyOrder
        {
            CreatedDate = now,
            CreatedBy = actor,
            OrderNo = orderNo,
            OrderDate = (request.OrderDate ?? DateTime.UtcNow).Date,
            SourceType = string.IsNullOrWhiteSpace(request.SourceType) ? "MANUAL" : request.SourceType.Trim().ToUpperInvariant(),
            FactoryId = request.FactoryId,
            AssigneeEmployeeId = request.AssigneeEmployeeId,
            DurationMinutes = Math.Max(0, request.DurationMinutes),
            DueDate = request.DueDate?.Date,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Priority = request.Priority is >= 1 and <= 3 ? request.Priority : 2,
            Status = request.Status is >= 1 and <= 5 ? request.Status : 1,
            ApprovalStatus = request.ApprovalStatus is >= 1 and <= 3 ? request.ApprovalStatus : 1,
            Description = request.Description?.Trim(),
            ReferencesJson = request.References is { Count: > 0 } ? JsonSerializer.Serialize(request.References) : null,
        };

        _context.DisassemblyOrders.Add(order);
        await _context.SaveChangesAsync(ct);

        await RebuildChildrenAsync(order, request, bomMap, actor, now, ct);
        await _context.SaveChangesAsync(ct);

        return (await GetByIdAsync(order.Id, ct))!;
    }

    public async Task<DisassemblyOrderDto> UpdateAsync(ulong id, SaveDisassemblyOrderRequest request, string currentUser, CancellationToken ct = default)
    {
        var order = await _context.DisassemblyOrders
            .Include(o => o.SourceItems)
            .Include(o => o.RecoveredItems)
            .Include(o => o.Operations)
            .Include(o => o.StatisticTickets)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null) throw new NotFoundException(nameof(DisassemblyOrder), id);
        await ValidateOrderRequestAsync(request, ct);

        var hasStats = order.StatisticTickets.Any(t => !t.IsDeleted);
        var hasIssued = order.SourceItems.Any(s => !s.IsDeleted && (s.IssuedQty > 0 || s.IssueStatus > 0));
        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;

        order.OrderDate = (request.OrderDate ?? order.OrderDate).Date;
        order.SourceType = string.IsNullOrWhiteSpace(request.SourceType) ? order.SourceType : request.SourceType.Trim().ToUpperInvariant();
        order.FactoryId = request.FactoryId;
        order.AssigneeEmployeeId = request.AssigneeEmployeeId;
        order.DurationMinutes = Math.Max(0, request.DurationMinutes);
        order.DueDate = request.DueDate?.Date;
        order.StartTime = request.StartTime;
        order.EndTime = request.EndTime;
        order.Priority = request.Priority is >= 1 and <= 3 ? request.Priority : order.Priority;
        order.ApprovalStatus = request.ApprovalStatus is >= 1 and <= 3 ? request.ApprovalStatus : order.ApprovalStatus;
        order.Description = request.Description?.Trim();
        order.ReferencesJson = request.References is { Count: > 0 } ? JsonSerializer.Serialize(request.References) : null;
        order.UpdatedDate = now;
        order.UpdatedBy = actor;

        if (!hasStats && !hasIssued)
        {
            foreach (var old in order.Operations.ToList()) _context.DisassemblyOrderOperations.Remove(old);
            foreach (var old in order.RecoveredItems.ToList()) _context.DisassemblyOrderRecoveredItems.Remove(old);
            foreach (var old in order.SourceItems.ToList()) _context.DisassemblyOrderSourceItems.Remove(old);
            await _context.SaveChangesAsync(ct);

            var bomMap = await LoadBomMapAsync(request.SourceItems, ct);
            await RebuildChildrenAsync(order, request, bomMap, actor, now, ct);
        }

        await _context.SaveChangesAsync(ct);
        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<DisassemblyOrderDto> ChangeStatusAsync(
        ulong id,
        ChangeDisassemblyStatusRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        if (request.Status is < 1 or > 5)
            throw new BusinessException("Trạng thái lệnh tháo dỡ không hợp lệ (1..5).");

        var order = await _context.DisassemblyOrders
            .Include(o => o.Operations)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null) throw new NotFoundException(nameof(DisassemblyOrder), id);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;

        if (request.Status == 3)
        {
            var incompleteOps = order.Operations.Where(op => !op.IsDeleted && op.Status != 3).ToList();
            if (incompleteOps.Count > 0)
            {
                if (string.Equals(request.OperationCompletionMode, "CompleteAll", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var op in incompleteOps)
                    {
                        op.Status = 3;
                        op.UpdatedDate = now;
                        op.UpdatedBy = actor;
                    }
                }
                else if (!string.Equals(request.OperationCompletionMode, "KeepAsIs", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BusinessException(
                        $"INCOMPLETE_OPERATIONS: Lệnh còn {incompleteOps.Count} công đoạn chưa hoàn thành.");
                }
            }
        }

        order.Status = request.Status;
        order.UpdatedDate = now;
        order.UpdatedBy = actor;
        await _context.SaveChangesAsync(ct);

        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<DisassemblyOrderDto> UpdateOperationStatusAsync(
        ulong orderId,
        ulong operationId,
        int status,
        string currentUser,
        CancellationToken ct = default)
    {
        if (status is < 1 or > 3) throw new BusinessException("Trạng thái công đoạn không hợp lệ (1..3).");

        var op = await _context.DisassemblyOrderOperations
            .FirstOrDefaultAsync(o => o.Id == operationId && o.DisassemblyOrderId == orderId, ct);
        if (op is null) throw new NotFoundException(nameof(DisassemblyOrderOperation), operationId);

        op.Status = status;
        op.UpdatedDate = DateTime.UtcNow;
        op.UpdatedBy = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        await _context.SaveChangesAsync(ct);

        return (await GetByIdAsync(orderId, ct))!;
    }

    public async Task<DisassemblyOrderDto> UpdateSourceIssueStatusAsync(
        ulong orderId,
        ulong sourceItemId,
        int issueStatus,
        string currentUser,
        CancellationToken ct = default)
    {
        if (issueStatus is < 0 or > 2) throw new BusinessException("Trạng thái nhận SP tháo dỡ không hợp lệ (0..2).");

        var item = await _context.DisassemblyOrderSourceItems
            .FirstOrDefaultAsync(i => i.Id == sourceItemId && i.DisassemblyOrderId == orderId, ct);
        if (item is null) throw new NotFoundException(nameof(DisassemblyOrderSourceItem), sourceItemId);

        item.IssueStatus = issueStatus;
        item.UpdatedDate = DateTime.UtcNow;
        item.UpdatedBy = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        await _context.SaveChangesAsync(ct);

        return (await GetByIdAsync(orderId, ct))!;
    }

    public async Task<bool> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var order = await _context.DisassemblyOrders
            .Include(o => o.SourceItems)
            .Include(o => o.RecoveredItems)
            .Include(o => o.Operations)
            .Include(o => o.StatisticTickets)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null) return false;
        if (order.StatisticTickets.Any(t => !t.IsDeleted))
        {
            throw new BusinessException("Lệnh tháo dỡ đã có Phiếu thống kê tháo dỡ, không thể xóa.");
        }

        var now = DateTime.UtcNow;
        order.IsDeleted = true;
        order.UpdatedDate = now;
        foreach (var x in order.SourceItems) { x.IsDeleted = true; x.UpdatedDate = now; }
        foreach (var x in order.RecoveredItems) { x.IsDeleted = true; x.UpdatedDate = now; }
        foreach (var x in order.Operations) { x.IsDeleted = true; x.UpdatedDate = now; }

        await _context.SaveChangesAsync(ct);
        return true;
    }

    public async Task<DisassemblyWarehouseDocResultDto> CreateGoodsIssueAsync(
        ulong id,
        CreateDisassemblyWarehouseDocRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        if (request.WarehouseId == 0) throw new BusinessException("Vui lòng chọn kho xuất sản phẩm đi tháo dỡ.");

        var order = await _context.DisassemblyOrders
            .Include(o => o.SourceItems)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null) throw new NotFoundException(nameof(DisassemblyOrder), id);
        if (order.Status == 5) throw new BusinessException("Lệnh tháo dỡ đã bị hủy, không thể tạo yêu cầu xuất kho.");

        var pending = order.SourceItems.Where(s => !s.IsDeleted && s.SourceQty - s.IssuedQty > 0.0001m).ToList();
        if (pending.Count == 0)
        {
            throw new BusinessException("Tất cả sản phẩm nguồn đi tháo dỡ đã được lập yêu cầu xuất.");
        }

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var issuePrefix = $"YCX-{order.OrderNo}-";
        var existingIssues = await _context.GoodsIssues
            .IgnoreQueryFilters()
            .Where(g => g.IssueNo.StartsWith(issuePrefix))
            .Select(g => g.IssueNo)
            .ToListAsync(ct);
        var issueNo = $"{issuePrefix}{GetNextDocSuffix(existingIssues, issuePrefix):D2}";

        var issue = new RFactory.Infrastructure.Entities.GoodsIssue
        {
            CreatedDate = now,
            CreatedBy = actor,
            IssueNo = issueNo,
            IssueType = 2,
            WarehouseId = (long)request.WarehouseId,
            ReferenceType = "DISASSEMBLY_ORDER",
            ReferenceId = (long)order.Id,
            IssueDate = (request.DocDate ?? now).Date,
            RequestDate = now.Date,
            RequiredDate = order.DueDate,
            FactoryId = (long?)order.FactoryId,
            Status = 1,
            Remark = string.IsNullOrWhiteSpace(request.Remark) ? $"Xuất sản phẩm đi tháo dỡ cho {order.OrderNo}" : request.Remark.Trim(),
        };

        _context.GoodsIssues.Add(issue);
        await _context.SaveChangesAsync(ct);

        decimal totalQty = 0m;
        var details = new List<GoodsIssueDetail>();
        foreach (var src in pending)
        {
            var reqQty = src.SourceQty - src.IssuedQty;
            totalQty += reqQty;
            details.Add(new GoodsIssueDetail
            {
                CreatedDate = now,
                CreatedBy = actor,
                GoodsIssueId = (long)issue.Id,
                ProductId = (long)src.SourceProductId,
                UnitId = (long)src.UnitId,
                Quantity = reqQty,
                RequestedQty = reqQty,
                ApprovedQty = 0m,
                Remark = $"Tháo dỡ theo lệnh {order.OrderNo}",
            });

            src.IssuedQty = src.SourceQty;
            src.IssueStatus = 2; // Đã nhận đủ (hoặc đang nhận)
            src.UpdatedDate = now;
            src.UpdatedBy = actor;
        }

        _context.GoodsIssueDetails.AddRange(details);
        AppendReference(order, "GOODS_ISSUE", issueNo, issue.Id);
        if (order.Status == 1) order.Status = 2;
        order.UpdatedDate = now;
        order.UpdatedBy = actor;
        await _context.SaveChangesAsync(ct);

        return new DisassemblyWarehouseDocResultDto
        {
            DocumentId = issue.Id,
            DocumentNo = issueNo,
            LineCount = details.Count,
            TotalQuantity = totalQty,
        };
    }

    public async Task<DisassemblyWarehouseDocResultDto> CreateQcRequestAsync(ulong id, string currentUser, CancellationToken ct = default)
    {
        var order = await _context.DisassemblyOrders
            .Include(o => o.RecoveredItems)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null) throw new NotFoundException(nameof(DisassemblyOrder), id);
        if (order.Status == 5) throw new BusinessException("Lệnh tháo dỡ đã bị hủy, không thể tạo yêu cầu kiểm tra chất lượng.");

        var recItems = order.RecoveredItems
            .Where(r => !r.IsDeleted && (r.ActualRecoveredQty > 0 || r.PlannedQty > 0))
            .OrderBy(r => r.SortOrder)
            .ToList();
        if (recItems.Count == 0) throw new BusinessException("Lệnh tháo dỡ chưa có thành phẩm thu hồi.");

        var prodIds = recItems.Select(r => r.RecoveredProductId).Distinct().ToList();
        var products = await _context.Products.AsNoTracking()
            .Where(p => prodIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        var unitIds = recItems.Where(r => r.UnitId.HasValue).Select(r => r.UnitId!.Value)
            .Concat(products.Values.Where(p => p.DefaultUnitId.HasValue).Select(p => (ulong)p.DefaultUnitId!.Value))
            .Where(u => u > 0).Distinct().ToList();
        var units = await _context.Units.AsNoTracking()
            .Where(u => unitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, ct);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        const string qcPrefix = "YCKT-TD-";
        var existingQcNos = await _context.QualityInspectionRequests
            .IgnoreQueryFilters()
            .Where(q => q.RequestNo.StartsWith(qcPrefix))
            .Select(q => q.RequestNo)
            .ToListAsync(ct);
        var nextSeq = GetNextDocSuffix(existingQcNos, qcPrefix);

        var created = new List<QualityInspectionRequest>();
        decimal totalQty = 0m;
        foreach (var rec in recItems)
        {
            var qty = rec.ActualRecoveredQty > 0 ? rec.ActualRecoveredQty : rec.PlannedQty;
            if (qty <= 0) continue;

            products.TryGetValue(rec.RecoveredProductId, out var prod);
            var resolvedUnitId = rec.UnitId is > 0 ? rec.UnitId.Value : (ulong)(prod?.DefaultUnitId ?? 0);
            units.TryGetValue(resolvedUnitId, out var unit);

            var reqNo = $"{qcPrefix}{nextSeq:D5}";
            nextSeq++;
            totalQty += qty;

            var qcReq = new QualityInspectionRequest
            {
                CreatedDate = now,
                CreatedBy = actor,
                RequestNo = reqNo,
                RequestDate = now.Date,
                Status = 1,
                InspectionPurpose = 1,
                InspectionObject = 1,
                ProductionOrderNo = order.OrderNo,
                ProductId = rec.RecoveredProductId,
                ProductCode = prod?.ProductCode,
                ProductName = prod?.ProductName,
                ProductionDeadline = order.DueDate,
                InspectionDueDate = order.DueDate ?? now.Date.AddDays(3),
                Priority = order.Priority,
                RequestedQuantity = qty,
                UnitId = resolvedUnitId > 0 ? resolvedUnitId : null,
                UnitName = unit?.UnitName,
                BaseUnitId = resolvedUnitId > 0 ? resolvedUnitId : null,
                BaseUnitName = unit?.UnitName,
                ConversionRate = 1m,
                ConversionFormula = "*",
                ConvertedQuantity = qty,
                Description = $"Kiểm tra chất lượng thành phẩm thu hồi từ Lệnh tháo dỡ {order.OrderNo}",
                ReferencesJson = JsonSerializer.Serialize(new[] { new DisassemblyReferenceDto { DocType = "DISASSEMBLY_ORDER", DocNo = order.OrderNo, DocId = order.Id } }),
            };

            _context.QualityInspectionRequests.Add(qcReq);
            created.Add(qcReq);
        }

        if (created.Count == 0)
            throw new BusinessException("Không có thành phẩm thu hồi nào có số lượng > 0 để kiểm tra.");

        await _context.SaveChangesAsync(ct);

        foreach (var qcReq in created)
        {
            AppendReference(order, "QC_REQUEST", qcReq.RequestNo, qcReq.Id);
        }
        order.UpdatedDate = now;
        order.UpdatedBy = actor;
        await _context.SaveChangesAsync(ct);

        return new DisassemblyWarehouseDocResultDto
        {
            DocumentId = created[0].Id,
            DocumentNo = string.Join(", ", created.Select(c => c.RequestNo)),
            LineCount = created.Count,
            TotalQuantity = totalQty,
        };
    }

    public async Task<DisassemblyWarehouseDocResultDto> CreateGoodsReceiptAsync(
        ulong id,
        CreateDisassemblyWarehouseDocRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        if (request.WarehouseId == 0) throw new BusinessException("Vui lòng chọn kho nhập thành phẩm thu hồi.");

        var order = await _context.DisassemblyOrders
            .Include(o => o.RecoveredItems)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null) throw new NotFoundException(nameof(DisassemblyOrder), id);
        if (order.Status == 5) throw new BusinessException("Lệnh tháo dỡ đã bị hủy, không thể tạo phiếu nhập kho.");

        var qcSettings = await SystemSettingService.ReadQcWarehouseSettingsAsync(_context, ct);
        var requireQcPassed = qcSettings.RequireBeforeWarehouseReceipt;

        var eligible = new List<(DisassemblyOrderRecoveredItem Item, decimal QtyToReceive)>();
        foreach (var rec in order.RecoveredItems.Where(r => !r.IsDeleted))
        {
            var maxEligible = requireQcPassed ? rec.QcPassedQty : (rec.ActualRecoveredQty > 0 ? rec.ActualRecoveredQty : 0m);
            var remaining = maxEligible - rec.ReceivedWarehouseQty;
            if (remaining > 0.0001m)
            {
                eligible.Add((rec, remaining));
            }
        }

        if (eligible.Count == 0)
        {
            throw new BusinessException(requireQcPassed
                ? "Chưa có thành phẩm thu hồi Đạt chất lượng nào khả dụng để nhập kho (hãy thống kê SL đạt hoặc tắt cổng KTCL trước nhập kho)."
                : "Chưa có thành phẩm thu hồi thực tế (hoặc toàn bộ đã được lập phiếu nhập kho).");
        }

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var rcPrefix = $"PNK-TD-{order.OrderNo}-";
        var existingRcs = await _context.GoodsReceipts
            .IgnoreQueryFilters()
            .Where(g => g.ReceiptNo.StartsWith(rcPrefix))
            .Select(g => g.ReceiptNo)
            .ToListAsync(ct);
        var receiptNo = $"{rcPrefix}{GetNextDocSuffix(existingRcs, rcPrefix):D2}";

        var receipt = new RFactory.Infrastructure.Entities.GoodsReceipt
        {
            CreatedDate = now,
            CreatedBy = actor,
            ReceiptNo = receiptNo,
            WarehouseId = (long)request.WarehouseId,
            ReferenceType = "DISASSEMBLY_ORDER",
            ReferenceId = (long)order.Id,
            ReceiptDate = (request.DocDate ?? now).Date,
            ReceiptType = 2,
            Status = 1,
            Remark = string.IsNullOrWhiteSpace(request.Remark) ? $"Nhập thành phẩm thu hồi từ {order.OrderNo}" : request.Remark.Trim(),
        };

        _context.GoodsReceipts.Add(receipt);
        await _context.SaveChangesAsync(ct);

        var missingUnitProdIds = eligible.Where(e => !(e.Item.UnitId is > 0)).Select(e => e.Item.RecoveredProductId).Distinct().ToList();
        var fallbackUnits = missingUnitProdIds.Count > 0
            ? await _context.Products.AsNoTracking().Where(p => missingUnitProdIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => (ulong)(p.DefaultUnitId ?? 0), ct)
            : new Dictionary<ulong, ulong>();

        decimal totalQty = 0m;
        var details = new List<GoodsReceiptDetail>();
        foreach (var (rec, qty) in eligible)
        {
            totalQty += qty;
            var unitId = rec.UnitId is > 0 ? rec.UnitId.Value : fallbackUnits.GetValueOrDefault(rec.RecoveredProductId);
            details.Add(new GoodsReceiptDetail
            {
                CreatedDate = now,
                CreatedBy = actor,
                GoodsReceiptId = (long)receipt.Id,
                ProductId = (long)rec.RecoveredProductId,
                UnitId = (long)unitId,
                Quantity = qty,
                ReceivedQty = qty,
                Remark = $"Thu hồi từ lệnh tháo dỡ {order.OrderNo}",
            });

            rec.ReceivedWarehouseQty += qty;
            rec.UpdatedDate = now;
            rec.UpdatedBy = actor;
        }

        _context.GoodsReceiptDetails.AddRange(details);
        AppendReference(order, "GOODS_RECEIPT", receiptNo, receipt.Id);
        order.UpdatedDate = now;
        order.UpdatedBy = actor;
        await _context.SaveChangesAsync(ct);

        return new DisassemblyWarehouseDocResultDto
        {
            DocumentId = receipt.Id,
            DocumentNo = receiptNo,
            LineCount = details.Count,
            TotalQuantity = totalQty,
        };
    }

    public async Task<byte[]> ExportExcelAsync(DisassemblyOrderFilterDto? filter = null, CancellationToken ct = default)
    {
        var rows = await GetAllAsync(filter, ct);
        using var wb = new XLWorkbook();

        QualityExcelExportHelper.AddTableSheet(
            wb,
            "Lệnh tháo dỡ",
            new (string, Func<DisassemblyOrderDto, object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Số lệnh tháo dỡ", o => o.OrderNo, null),
                ("Ngày lập", o => o.OrderDate, XLAlignmentHorizontalValues.Center),
                ("Lệnh tháo dỡ theo", o => o.SourceType, null),
                ("Đơn vị thực hiện", o => o.FactoryName ?? "", null),
                ("Trạng thái", o => StatusLabel(o.Status), XLAlignmentHorizontalValues.Center),
                ("Tiến độ tháo dỡ (%)", o => o.DisassemblyProgressPercent, XLAlignmentHorizontalValues.Right),
                ("Tiến độ thu hồi (%)", o => o.RecoveryProgressPercent, XLAlignmentHorizontalValues.Right),
                ("Hạn tháo dỡ", o => o.DueDate, XLAlignmentHorizontalValues.Center),
            },
            rows);

        var srcRows = rows.SelectMany(o => o.SourceItems.Select(s => (o.OrderNo, Src: s))).ToList();
        QualityExcelExportHelper.AddTableSheet(
            wb,
            "SP tháo dỡ",
            new (string, Func<(string OrderNo, DisassemblyOrderSourceItemDto Src), object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Số lệnh tháo dỡ", x => x.OrderNo, null),
                ("Mã SP tháo dỡ", x => x.Src.SourceProductCode ?? "", null),
                ("Tên SP tháo dỡ", x => x.Src.SourceProductName ?? "", null),
                ("SL nguồn", x => x.Src.SourceQty, XLAlignmentHorizontalValues.Right),
                ("SL đã xuất", x => x.Src.IssuedQty, XLAlignmentHorizontalValues.Right),
                ("SL đã tháo", x => x.Src.DisassembledQty, XLAlignmentHorizontalValues.Right),
                ("BOM tháo dỡ", x => x.Src.DisassemblyBomCode ?? "", null),
            },
            srcRows);

        var recRows = rows.SelectMany(o => o.RecoveredItems.Select(r => (o.OrderNo, Rec: r))).ToList();
        QualityExcelExportHelper.AddTableSheet(
            wb,
            "Thành phẩm thu hồi",
            new (string, Func<(string OrderNo, DisassemblyOrderRecoveredItemDto Rec), object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Số lệnh tháo dỡ", x => x.OrderNo, null),
                ("Mã TP thu hồi", x => x.Rec.RecoveredProductCode ?? "", null),
                ("Tên TP thu hồi", x => x.Rec.RecoveredProductName ?? "", null),
                ("SL dự kiến thu hồi", x => x.Rec.PlannedQty, XLAlignmentHorizontalValues.Right),
                ("SL thu hồi thực tế", x => x.Rec.ActualRecoveredQty, XLAlignmentHorizontalValues.Right),
                ("SL đạt", x => x.Rec.QcPassedQty, XLAlignmentHorizontalValues.Right),
                ("SL đã nhập kho", x => x.Rec.ReceivedWarehouseQty, XLAlignmentHorizontalValues.Right),
            },
            recRows);

        return QualityExcelExportHelper.ToBytes(wb);
    }

    private IQueryable<DisassemblyOrder> BuildFilteredQuery(DisassemblyOrderFilterDto? filter, bool includeStatus)
    {
        var query = _context.DisassemblyOrders.AsNoTracking().AsQueryable();

        if (includeStatus && filter?.Status is > 0)
            query = query.Where(o => o.Status == filter.Status.Value);

        if (!string.IsNullOrWhiteSpace(filter?.SourceType))
            query = query.Where(o => o.SourceType == filter.SourceType.Trim().ToUpperInvariant());

        if (filter?.FactoryId is > 0)
            query = query.Where(o => o.FactoryId == filter.FactoryId.Value);

        if (filter?.FromDate.HasValue == true)
            query = query.Where(o => o.OrderDate >= filter.FromDate.Value.Date);

        if (filter?.ToDate.HasValue == true)
            query = query.Where(o => o.OrderDate <= filter.ToDate.Value.Date);

        return query;
    }

    private async Task ValidateOrderRequestAsync(SaveDisassemblyOrderRequest request, CancellationToken ct)
    {
        if (request.StartTime.HasValue && request.EndTime.HasValue && request.EndTime.Value < request.StartTime.Value)
            throw new BusinessException("Thời gian kết thúc không được nhỏ hơn thời gian bắt đầu.");

        if (request.SourceItems is null || request.SourceItems.Count == 0)
            throw new BusinessException("Lệnh tháo dỡ phải có ít nhất một Sản phẩm tháo dỡ.");

        foreach (var item in request.SourceItems)
        {
            if (item.SourceProductId == 0 || item.UnitId == 0)
                throw new BusinessException("Sản phẩm nguồn và ĐVT là bắt buộc.");
            if (item.SourceQty <= 0)
                throw new BusinessException("Số lượng sản phẩm cần tháo dỡ phải lớn hơn 0.");
            if (item.ConversionRate < 0)
                throw new BusinessException("Tỷ lệ quy đổi không được âm.");
            if (!await _context.Products.AnyAsync(p => p.Id == item.SourceProductId, ct))
                throw new BusinessException($"Không tìm thấy sản phẩm #{item.SourceProductId}.");
        }
    }

    private async Task<Dictionary<ulong, DisassemblyBom>> LoadBomMapAsync(
        IEnumerable<SaveDisassemblyOrderSourceItemRequest> items,
        CancellationToken ct)
    {
        var explicitIds = items.Where(i => i.DisassemblyBomId is > 0).Select(i => i.DisassemblyBomId!.Value).Distinct().ToList();
        var prodIds = items.Select(i => i.SourceProductId).Distinct().ToList();

        var boms = await _context.DisassemblyBoms
            .AsNoTracking()
            .Include(b => b.Outputs)
            .Include(b => b.Operations)
            .Where(b => explicitIds.Contains(b.Id) || (prodIds.Contains(b.SourceProductId) && b.IsActive))
            .ToListAsync(ct);

        return boms.ToDictionary(b => b.Id);
    }

    private async Task RebuildChildrenAsync(
        DisassemblyOrder order,
        SaveDisassemblyOrderRequest request,
        Dictionary<ulong, DisassemblyBom> bomMap,
        string actor,
        DateTime now,
        CancellationToken ct)
    {
        var allBoms = bomMap.Values.ToList();
        var sort = 1;

        var routingIds = allBoms.Where(b => b.RoutingId.HasValue).Select(b => (long)b.RoutingId!.Value)
            .Concat(request.SourceItems.Where(s => s.RoutingId.HasValue).Select(s => (long)s.RoutingId!.Value))
            .Distinct().ToList();

        var routingOpsMap = routingIds.Count > 0
            ? (await _context.RoutingOperations.AsNoTracking()
                .Where(op => op.RoutingId.HasValue && routingIds.Contains(op.RoutingId.Value))
                .OrderBy(op => op.Sequence)
                .ToListAsync(ct))
                .GroupBy(op => (ulong)op.RoutingId!.Value)
                .ToDictionary(g => g.Key, g => g.ToList())
            : new Dictionary<ulong, List<RoutingOperation>>();

        foreach (var reqSrc in request.SourceItems)
        {
            DisassemblyBom? bom = null;
            if (reqSrc.DisassemblyBomId is > 0 && bomMap.TryGetValue(reqSrc.DisassemblyBomId.Value, out var ex))
            {
                bom = ex;
            }
            else
            {
                bom = allBoms.Where(b => b.SourceProductId == reqSrc.SourceProductId && b.IsActive)
                    .OrderByDescending(b => b.IsDefault).FirstOrDefault();
            }

            var rate = reqSrc.ConversionRate > 0 ? reqSrc.ConversionRate : 1m;
            var formula = string.IsNullOrWhiteSpace(reqSrc.ConversionFormula) ? "*" : reqSrc.ConversionFormula.Trim();
            var baseQty = formula == "/" ? Math.Round(reqSrc.SourceQty / rate, 4) : Math.Round(reqSrc.SourceQty * rate, 4);

            var srcEntity = new DisassemblyOrderSourceItem
            {
                CreatedDate = now,
                CreatedBy = actor,
                DisassemblyOrderId = order.Id,
                SourceDocType = reqSrc.SourceDocType,
                SourceDocId = reqSrc.SourceDocId,
                SourceDocNo = reqSrc.SourceDocNo,
                SourceProductId = reqSrc.SourceProductId,
                UnitId = reqSrc.UnitId,
                BaseUnitId = reqSrc.BaseUnitId ?? reqSrc.UnitId,
                ConversionRate = rate,
                ConversionFormula = formula,
                SourceQty = reqSrc.SourceQty,
                BaseSourceQty = baseQty,
                DisassemblyBomId = bom?.Id ?? reqSrc.DisassemblyBomId,
                BomType = bom?.BomType ?? 1,
                RoutingId = reqSrc.RoutingId ?? bom?.RoutingId,
                IssueStatus = 0,
                SortOrder = reqSrc.SortOrder > 0 ? reqSrc.SortOrder : sort++,
            };

            _context.DisassemblyOrderSourceItems.Add(srcEntity);
            await _context.SaveChangesAsync(ct);

            if (bom != null)
            {
                var rSort = 1;
                var lossFactor = Math.Max(0m, 1m - (bom.LossRatePercent / 100m));
                foreach (var outLine in bom.Outputs.Where(o => !o.IsDeleted).OrderBy(o => o.SortOrder))
                {
                    var planned = bom.BomType == 2
                        ? Math.Round(reqSrc.SourceQty * outLine.FixedQuantity, 4)
                        : Math.Round(reqSrc.SourceQty * lossFactor * (outLine.RecoveryRatePercent / 100m), 4);

                    _context.DisassemblyOrderRecoveredItems.Add(new DisassemblyOrderRecoveredItem
                    {
                        CreatedDate = now,
                        CreatedBy = actor,
                        DisassemblyOrderId = order.Id,
                        SourceItemId = srcEntity.Id,
                        RecoveredProductId = outLine.RecoveredProductId,
                        UnitId = outLine.UnitId,
                        OutputNature = outLine.OutputNature,
                        RecoveryRateOrQty = bom.BomType == 2 ? outLine.FixedQuantity : outLine.RecoveryRatePercent,
                        PlannedQty = planned,
                        SortOrder = rSort++,
                    });
                }

                // Operations from DisassemblyBom.Operations or Routing
                if (bom.Operations.Any(op => !op.IsDeleted))
                {
                    foreach (var op in bom.Operations.Where(op => !op.IsDeleted).OrderBy(op => op.SequenceNo))
                    {
                        _context.DisassemblyOrderOperations.Add(new DisassemblyOrderOperation
                        {
                            CreatedDate = now,
                            CreatedBy = actor,
                            DisassemblyOrderId = order.Id,
                            SourceItemId = srcEntity.Id,
                            OperationCode = op.OperationCode,
                            OperationName = op.OperationName,
                            SequenceNo = op.SequenceNo,
                            Status = 1,
                        });
                    }
                }
                else if (srcEntity.RoutingId.HasValue && routingOpsMap.TryGetValue(srcEntity.RoutingId.Value, out var rOps))
                {
                    foreach (var op in rOps)
                    {
                        _context.DisassemblyOrderOperations.Add(new DisassemblyOrderOperation
                        {
                            CreatedDate = now,
                            CreatedBy = actor,
                            DisassemblyOrderId = order.Id,
                            SourceItemId = srcEntity.Id,
                            RoutingOperationId = op.Id,
                            OperationCode = op.RoutingOperationCode ?? $"OP{op.Sequence ?? 1:D2}",
                            OperationName = op.RoutingOperationName ?? "Công đoạn",
                            SequenceNo = op.Sequence ?? 1,
                            Status = 1,
                        });
                    }
                }
            }
        }
    }

    private static void AppendReference(DisassemblyOrder order, string docType, string docNo, ulong docId)
    {
        var refs = ParseReferences(order.ReferencesJson);
        if (!refs.Any(r => r.DocType == docType && r.DocNo == docNo))
        {
            refs.Add(new DisassemblyReferenceDto { DocType = docType, DocNo = docNo, DocId = docId });
            order.ReferencesJson = JsonSerializer.Serialize(refs);
        }
    }

    private static List<DisassemblyReferenceDto> ParseReferences(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<DisassemblyReferenceDto>();
        try { return JsonSerializer.Deserialize<List<DisassemblyReferenceDto>>(json) ?? new List<DisassemblyReferenceDto>(); }
        catch { return new List<DisassemblyReferenceDto>(); }
    }

    private static string StatusLabel(int status) => status switch
    {
        1 => "Chưa thực hiện",
        2 => "Đang thực hiện",
        3 => "Đã hoàn thành",
        4 => "Tạm dừng",
        5 => "Hủy bỏ",
        _ => "Không xác định",
    };

    private static int GetNextDocSuffix(IEnumerable<string?> existingNos, string prefix)
    {
        var max = 0;
        foreach (var no in existingNos)
        {
            if (string.IsNullOrWhiteSpace(no) || !no.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            var tail = no[prefix.Length..];
            if (int.TryParse(tail, out var n) && n > max) max = n;
        }
        return max + 1;
    }

    private async Task<List<DisassemblyOrderDto>> HydrateDtosAsync(List<DisassemblyOrder> orders, CancellationToken ct)
    {
        if (orders.Count == 0) return new List<DisassemblyOrderDto>();

        var factoryIds = orders.Where(o => o.FactoryId.HasValue).Select(o => o.FactoryId!.Value).Distinct().ToList();
        var empIds = orders.Where(o => o.AssigneeEmployeeId.HasValue).Select(o => o.AssigneeEmployeeId!.Value).Distinct().ToList();
        var prodIds = orders.SelectMany(o => o.SourceItems).Select(s => s.SourceProductId)
            .Concat(orders.SelectMany(o => o.RecoveredItems).Select(r => r.RecoveredProductId))
            .Distinct().ToList();
        var unitIds = orders.SelectMany(o => o.SourceItems).SelectMany(s => new[] { s.UnitId, s.BaseUnitId ?? 0 })
            .Concat(orders.SelectMany(o => o.RecoveredItems).Where(r => r.UnitId.HasValue).Select(r => r.UnitId!.Value))
            .Where(x => x > 0).Distinct().ToList();
        var bomIds = orders.SelectMany(o => o.SourceItems).Where(s => s.DisassemblyBomId.HasValue).Select(s => s.DisassemblyBomId!.Value).Distinct().ToList();

        var factories = await _context.Factories.AsNoTracking().Where(f => factoryIds.Contains(f.Id))
            .Select(f => new { f.Id, f.FactoryCode, f.FactoryName }).ToDictionaryAsync(f => f.Id, ct);
        var employees = await _context.Employees.AsNoTracking().Where(e => empIds.Contains(e.Id))
            .Select(e => new { e.Id, Name = e.FullName ?? e.EmployeeCode }).ToDictionaryAsync(e => e.Id, ct);
        var products = await _context.Products.AsNoTracking().Where(p => prodIds.Contains(p.Id))
            .Select(p => new { p.Id, p.ProductCode, p.ProductName }).ToDictionaryAsync(p => p.Id, ct);
        var units = await _context.Units.AsNoTracking().Where(u => unitIds.Contains(u.Id))
            .Select(u => new { u.Id, u.UnitName }).ToDictionaryAsync(u => u.Id, ct);
        var boms = await _context.DisassemblyBoms.AsNoTracking().Where(b => bomIds.Contains(b.Id))
            .Select(b => new { b.Id, b.BomCode }).ToDictionaryAsync(b => b.Id, ct);

        return orders.Select(o =>
        {
            factories.TryGetValue(o.FactoryId ?? 0, out var fac);
            employees.TryGetValue(o.AssigneeEmployeeId ?? 0, out var emp);

            var activeSrc = o.SourceItems.Where(s => !s.IsDeleted).OrderBy(s => s.SortOrder).ToList();
            var activeRec = o.RecoveredItems.Where(r => !r.IsDeleted).OrderBy(r => r.SortOrder).ToList();
            var activeOps = o.Operations.Where(op => !op.IsDeleted).OrderBy(op => op.SequenceNo).ToList();
            var activeTickets = o.StatisticTickets.Where(t => !t.IsDeleted).OrderByDescending(t => t.StartTime).ToList();

            var totalSrc = activeSrc.Sum(s => s.SourceQty);
            var doneSrc = activeSrc.Sum(s => s.DisassembledQty);
            var totalRec = activeRec.Sum(r => r.PlannedQty);
            var doneRec = activeRec.Sum(r => r.ActualRecoveredQty);

            return new DisassemblyOrderDto
            {
                Id = o.Id,
                OrderNo = o.OrderNo,
                OrderDate = o.OrderDate,
                SourceType = o.SourceType,
                FactoryId = o.FactoryId,
                FactoryCode = fac?.FactoryCode,
                FactoryName = fac?.FactoryName,
                AssigneeEmployeeId = o.AssigneeEmployeeId,
                AssigneeEmployeeName = emp?.Name,
                DurationMinutes = o.DurationMinutes,
                DueDate = o.DueDate,
                StartTime = o.StartTime,
                EndTime = o.EndTime,
                Priority = o.Priority,
                Status = o.Status,
                ApprovalStatus = o.ApprovalStatus,
                Description = o.Description,
                References = ParseReferences(o.ReferencesJson),
                DisassemblyProgressPercent = totalSrc > 0 ? Math.Min(100m, Math.Round(doneSrc / totalSrc * 100m, 2)) : 0m,
                RecoveryProgressPercent = totalRec > 0 ? Math.Min(100m, Math.Round(doneRec / totalRec * 100m, 2)) : 0m,
                ActualStartTime = activeTickets.Count > 0 ? activeTickets.Min(t => t.StartTime) : null,
                ActualEndTime = activeTickets.Count > 0 ? activeTickets.Max(t => t.EndTime) : null,
                ActualDurationMinutes = activeTickets.Sum(t => t.ActualDurationMinutes),
                ActualDowntimeMinutes = activeTickets.Sum(t => t.DowntimeMinutes),
                CreatedDate = o.CreatedDate,
                CreatedBy = o.CreatedBy,
                SourceItems = activeSrc.Select(s =>
                {
                    products.TryGetValue(s.SourceProductId, out var pr);
                    units.TryGetValue(s.UnitId, out var u);
                    units.TryGetValue(s.BaseUnitId ?? 0, out var bu);
                    boms.TryGetValue(s.DisassemblyBomId ?? 0, out var bm);
                    return new DisassemblyOrderSourceItemDto
                    {
                        Id = s.Id,
                        DisassemblyOrderId = s.DisassemblyOrderId,
                        SourceDocType = s.SourceDocType,
                        SourceDocId = s.SourceDocId,
                        SourceDocNo = s.SourceDocNo,
                        SourceProductId = s.SourceProductId,
                        SourceProductCode = pr?.ProductCode,
                        SourceProductName = pr?.ProductName,
                        UnitId = s.UnitId,
                        UnitName = u?.UnitName,
                        BaseUnitId = s.BaseUnitId,
                        BaseUnitName = bu?.UnitName,
                        ConversionRate = s.ConversionRate,
                        ConversionFormula = s.ConversionFormula,
                        SourceQty = s.SourceQty,
                        BaseSourceQty = s.BaseSourceQty,
                        DisassemblyBomId = s.DisassemblyBomId,
                        DisassemblyBomCode = bm?.BomCode,
                        BomType = s.BomType,
                        RoutingId = s.RoutingId,
                        IssueStatus = s.IssueStatus,
                        IssuedQty = s.IssuedQty,
                        DisassembledQty = s.DisassembledQty,
                        PassedDisassembledQty = s.PassedDisassembledQty,
                        SortOrder = s.SortOrder,
                    };
                }).ToList(),
                RecoveredItems = activeRec.Select(r =>
                {
                    products.TryGetValue(r.RecoveredProductId, out var pr);
                    units.TryGetValue(r.UnitId ?? 0, out var u);
                    return new DisassemblyOrderRecoveredItemDto
                    {
                        Id = r.Id,
                        DisassemblyOrderId = r.DisassemblyOrderId,
                        SourceItemId = r.SourceItemId,
                        RecoveredProductId = r.RecoveredProductId,
                        RecoveredProductCode = pr?.ProductCode,
                        RecoveredProductName = pr?.ProductName,
                        UnitId = r.UnitId,
                        UnitName = u?.UnitName,
                        OutputNature = r.OutputNature,
                        RecoveryRateOrQty = r.RecoveryRateOrQty,
                        PlannedQty = r.PlannedQty,
                        ActualRecoveredQty = r.ActualRecoveredQty,
                        QcPassedQty = r.QcPassedQty,
                        ReceivedWarehouseQty = r.ReceivedWarehouseQty,
                        SortOrder = r.SortOrder,
                    };
                }).ToList(),
                Operations = activeOps.Select(op => new DisassemblyOrderOperationDto
                {
                    Id = op.Id,
                    SourceItemId = op.SourceItemId,
                    RoutingOperationId = op.RoutingOperationId,
                    OperationCode = op.OperationCode,
                    OperationName = op.OperationName,
                    SequenceNo = op.SequenceNo,
                    Status = op.Status,
                }).ToList(),
                StatisticTickets = activeTickets.Select(t => new DisassemblyStatisticTicketDto
                {
                    Id = t.Id,
                    TicketNo = t.TicketNo,
                    TicketDate = t.TicketDate,
                    DisassemblyOrderId = t.DisassemblyOrderId,
                    DisassemblyOrderNo = t.DisassemblyOrderNo,
                    TrackByOperator = t.TrackByOperator,
                    TrackByMachine = t.TrackByMachine,
                    ShiftId = t.ShiftId,
                    RecorderEmployeeId = t.RecorderEmployeeId,
                    StartTime = t.StartTime,
                    EndTime = t.EndTime,
                    DowntimeMinutes = t.DowntimeMinutes,
                    ActualDurationMinutes = t.ActualDurationMinutes,
                    Remark = t.Remark,
                    CreatedDate = t.CreatedDate,
                }).ToList(),
            };
        }).ToList();
    }
}
