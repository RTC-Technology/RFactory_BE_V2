using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Application.Modules.Packing.DTOs;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Infrastructure.Data;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Exceptions;

namespace RFactory.Application.Modules.Packing.Services;

public class PackingOrderService : IPackingOrderService
{
    private readonly RFactoryContext _context;

    public PackingOrderService(RFactoryContext context)
    {
        _context = context;
    }

    public async Task<List<PackingOrderDto>> GetAllAsync(PackingOrderFilterDto? filter = null, CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(filter, includeStatus: true);
        var orders = await query
            .Include(o => o.PrePackItems)
            .Include(o => o.Materials)
            .Include(o => o.Packages)
            .OrderByDescending(o => o.OrderDate)
            .ThenByDescending(o => o.Id)
            .ToListAsync(ct);

        var dtos = await HydrateDtosAsync(orders, includeLogs: false, ct);

        if (!string.IsNullOrWhiteSpace(filter?.Keyword))
        {
            var kw = filter.Keyword.Trim().ToLowerInvariant();
            dtos = dtos.Where(d =>
                    d.OrderNo.ToLowerInvariant().Contains(kw) ||
                    (d.ProductionOrderNo?.ToLowerInvariant().Contains(kw) ?? false) ||
                    (d.FactoryName?.ToLowerInvariant().Contains(kw) ?? false) ||
                    d.PrePackItems.Any(p =>
                        (p.ProductCode?.ToLowerInvariant().Contains(kw) ?? false) ||
                        (p.ProductName?.ToLowerInvariant().Contains(kw) ?? false)))
                .ToList();
        }

        return dtos;
    }

    public async Task<PackingOrderStatusCountsDto> GetStatusCountsAsync(PackingOrderFilterDto? filter = null, CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(filter, includeStatus: false);
        var grouped = await query
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var dict = grouped.ToDictionary(x => x.Status, x => x.Count);
        return new PackingOrderStatusCountsDto
        {
            All = grouped.Sum(x => x.Count),
            NotStarted = dict.GetValueOrDefault(1),
            InProgress = dict.GetValueOrDefault(2),
            Completed = dict.GetValueOrDefault(3),
            Paused = dict.GetValueOrDefault(4),
            Cancelled = dict.GetValueOrDefault(5),
        };
    }

    public async Task<PackingOrderDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var order = await _context.PackingOrders
            .AsNoTracking()
            .Include(o => o.PrePackItems)
            .Include(o => o.Materials)
            .Include(o => o.Packages)
            .Include(o => o.ExecutionLogs)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null) return null;
        return (await HydrateDtosAsync(new List<PackingOrder> { order }, includeLogs: true, ct)).First();
    }

    public async Task<string> GetNextOrderNoAsync(CancellationToken ct = default)
    {
        var existing = await _context.PackingOrders
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(o => o.OrderNo)
            .ToListAsync(ct);

        var maxNum = 0;
        var rx = new Regex(@"^LDG(\d+)$", RegexOptions.IgnoreCase);
        foreach (var no in existing)
        {
            var m = rx.Match(no ?? string.Empty);
            if (m.Success && int.TryParse(m.Groups[1].Value, out var n) && n > maxNum)
            {
                maxNum = n;
            }
        }

        return $"LDG{(maxNum + 1):D5}";
    }

    public async Task<SavePackingOrderRequest> PrefillFromProductionOrdersAsync(List<ulong> productionOrderIds, CancellationToken ct = default)
    {
        var ids = (productionOrderIds ?? new List<ulong>()).Where(x => x > 0).Distinct().ToList();
        if (ids.Count == 0)
        {
            throw new BusinessException("Vui lòng chọn ít nhất một Lệnh sản xuất.");
        }

        var prodOrders = await _context.ProductionOrders
            .AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToListAsync(ct);

        if (prodOrders.Count == 0)
        {
            throw new BusinessException("Không tìm thấy Lệnh sản xuất được chọn.");
        }

        var prodIds = prodOrders.Select(p => p.ProductId).Distinct().ToList();
        var prodDefaults = await _context.Products
            .AsNoTracking()
            .Where(p => prodIds.Contains(p.Id))
            .Select(p => new { p.Id, UnitId = (ulong?)p.DefaultUnitId })
            .ToDictionaryAsync(p => p.Id, ct);

        var activeBoms = await _context.PackingBoms
            .AsNoTracking()
            .Include(b => b.Materials)
            .Where(b => prodIds.Contains(b.ProductId) && b.IsActive)
            .OrderByDescending(b => b.IsDefault)
            .ThenByDescending(b => b.Id)
            .ToListAsync(ct);

        var prePackItems = new List<SavePackingOrderPrePackItemRequest>();
        var grouped = prodOrders.GroupBy(p => new
        {
            p.ProductId,
            UnitId = p.UnitId ?? prodDefaults.GetValueOrDefault(p.ProductId)?.UnitId ?? 0,
            LotNo = (p.BatchNo ?? string.Empty).Trim(),
        });

        var sort = 1;
        foreach (var grp in grouped)
        {
            var qty = grp.Sum(x => x.CompletedQuantity > 0 ? x.CompletedQuantity : x.PlannedQuantity);
            var first = grp.First();
            var bom = activeBoms.FirstOrDefault(b => b.ProductId == grp.Key.ProductId && (grp.Key.UnitId == 0 || b.PrePackUnitId == grp.Key.UnitId))
                      ?? activeBoms.FirstOrDefault(b => b.ProductId == grp.Key.ProductId);

            prePackItems.Add(new SavePackingOrderPrePackItemRequest
            {
                SourceProductionOrderId = grp.Count() == 1 ? first.Id : null,
                SourceProductionOrderNo = string.Join(", ", grp.Select(x => x.OrderNo).Distinct()),
                ProductId = grp.Key.ProductId,
                PrePackUnitId = grp.Key.UnitId > 0 ? grp.Key.UnitId : bom?.PrePackUnitId ?? 0,
                LotNo = string.IsNullOrEmpty(grp.Key.LotNo) ? null : grp.Key.LotNo,
                ManufactureDate = first.ActualStartDate ?? first.PlannedStartDate,
                PackingBomId = bom?.Id,
                PackUnitId = bom?.PackUnitId,
                ConversionRate = bom?.ConversionRate ?? 1m,
                MinConversionRate = bom?.MinConversionRate,
                MaxConversionRate = bom?.MaxConversionRate,
                PrePackQty = qty,
                SortOrder = sort++,
            });
        }

        var refs = prodOrders
            .Select(p => new PackingReferenceDto { DocType = "PRODUCTION_ORDER", DocNo = p.OrderNo, DocId = p.Id })
            .ToList();

        return new SavePackingOrderRequest
        {
            OrderNo = await GetNextOrderNoAsync(ct),
            OrderDate = DateTime.UtcNow.Date,
            SourceType = "PRODUCTION_ORDER",
            ProductionOrderId = prodOrders.First().Id,
            ProductionOrderNo = prodOrders.First().OrderNo,
            FactoryId = prodOrders.First().FactoryId,
            DueDate = prodOrders.Max(p => p.PlannedEndDate),
            Priority = 2,
            Status = 1,
            ApprovalStatus = 1,
            References = refs,
            PrePackItems = prePackItems,
        };
    }

    public async Task<PackingOrderDto> CreateAsync(SavePackingOrderRequest request, string currentUser, CancellationToken ct = default)
    {
        var settings = await SystemSettingService.ReadPackingSettingsAsync(_context, ct);
        await ValidateOrderRequestAsync(request, ct);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var orderNo = string.IsNullOrWhiteSpace(request.OrderNo)
            ? await GetNextOrderNoAsync(ct)
            : request.OrderNo.Trim();

        if (await _context.PackingOrders.IgnoreQueryFilters().AnyAsync(o => o.OrderNo == orderNo, ct))
        {
            throw new BusinessException($"Số lệnh đóng gói '{orderNo}' đã tồn tại.");
        }

        var bomMap = await LoadBomMapAsync(request.PrePackItems, ct);

        var order = new PackingOrder
        {
            CreatedDate = now,
            CreatedBy = actor,
            OrderNo = orderNo,
            OrderDate = (request.OrderDate ?? DateTime.UtcNow).Date,
            SourceType = string.IsNullOrWhiteSpace(request.SourceType) ? "PRODUCTION_ORDER" : request.SourceType.Trim().ToUpperInvariant(),
            ProductionOrderId = request.ProductionOrderId,
            ProductionOrderNo = request.ProductionOrderNo?.Trim(),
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

        var itemsAndMats = BuildOrderPrePackAndMaterials(request, bomMap, settings, actor, now);
        foreach (var item in itemsAndMats.PrePackItems) order.PrePackItems.Add(item);
        foreach (var mat in itemsAndMats.Materials) order.Materials.Add(mat);

        _context.PackingOrders.Add(order);
        await _context.SaveChangesAsync(ct);

        return (await GetByIdAsync(order.Id, ct))!;
    }

    public async Task<PackingOrderDto> UpdateAsync(ulong id, SavePackingOrderRequest request, string currentUser, CancellationToken ct = default)
    {
        var order = await _context.PackingOrders
            .Include(o => o.PrePackItems)
            .Include(o => o.Materials)
            .Include(o => o.Packages)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
        {
            throw new NotFoundException(nameof(PackingOrder), id);
        }

        var settings = await SystemSettingService.ReadPackingSettingsAsync(_context, ct);
        await ValidateOrderRequestAsync(request, ct);

        var hasPackedPackages = order.Packages.Any(p => !p.IsDeleted && p.PackingStatus == 1);
        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;

        order.OrderDate = (request.OrderDate ?? order.OrderDate).Date;
        order.SourceType = string.IsNullOrWhiteSpace(request.SourceType) ? order.SourceType : request.SourceType.Trim().ToUpperInvariant();
        order.ProductionOrderId = request.ProductionOrderId;
        order.ProductionOrderNo = request.ProductionOrderNo?.Trim();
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

        if (!hasPackedPackages)
        {
            var bomMap = await LoadBomMapAsync(request.PrePackItems, ct);

            // Preserve any previously issued qty on matching material lines
            var previousIssued = order.Materials
                .Where(m => !m.IsDeleted)
                .GroupBy(m => (m.MaterialProductId, m.SourceProductId, m.LotNo ?? string.Empty))
                .ToDictionary(g => g.Key, g => g.Sum(x => x.IssuedQty));

            foreach (var old in order.PrePackItems.ToList()) _context.PackingOrderPrePackItems.Remove(old);
            foreach (var old in order.Materials.ToList()) _context.PackingOrderMaterials.Remove(old);
            foreach (var oldPkg in order.Packages.ToList()) _context.PackingOrderPackages.Remove(oldPkg);

            var rebuilt = BuildOrderPrePackAndMaterials(request, bomMap, settings, actor, now);
            foreach (var item in rebuilt.PrePackItems)
            {
                item.PackingOrderId = id;
                order.PrePackItems.Add(item);
            }
            foreach (var mat in rebuilt.Materials)
            {
                mat.PackingOrderId = id;
                if (previousIssued.TryGetValue((mat.MaterialProductId, mat.SourceProductId, mat.LotNo ?? string.Empty), out var prevIssued))
                {
                    mat.IssuedQty = prevIssued;
                }
                order.Materials.Add(mat);
            }
        }

        if (request.PackageActualQtys is { Count: > 0 })
        {
            var pkgMap = order.Packages.Where(p => !p.IsDeleted).ToDictionary(p => p.Id);
            foreach (var upd in request.PackageActualQtys)
            {
                if (pkgMap.TryGetValue(upd.PackageId, out var pkg))
                {
                    if (upd.ActualPrePackQty < 0)
                    {
                        throw new BusinessException($"SL SP trước đóng gói thực tế của mã '{pkg.PackageCode}' không được âm.");
                    }
                    pkg.ActualPrePackQty = upd.ActualPrePackQty;
                    pkg.UpdatedDate = now;
                    pkg.UpdatedBy = actor;
                }
            }

            ValidatePackageTotalsAndPolicy(order, settings);
        }

        await _context.SaveChangesAsync(ct);
        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<PackingOrderDto> ChangeStatusAsync(ulong id, int status, string currentUser, CancellationToken ct = default)
    {
        if (status is < 1 or > 5)
        {
            throw new BusinessException("Trạng thái lệnh đóng gói không hợp lệ (1..5).");
        }

        var order = await _context.PackingOrders.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (order is null)
        {
            throw new NotFoundException(nameof(PackingOrder), id);
        }

        order.Status = status;
        order.UpdatedDate = DateTime.UtcNow;
        order.UpdatedBy = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        await _context.SaveChangesAsync(ct);

        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<bool> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var order = await _context.PackingOrders
            .Include(o => o.PrePackItems)
            .Include(o => o.Materials)
            .Include(o => o.Packages)
            .Include(o => o.ExecutionLogs)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null) return false;

        if (order.Packages.Any(p => !p.IsDeleted && p.PackingStatus == 1))
        {
            throw new BusinessException("Lệnh đóng gói đã có sản phẩm được ghi nhận đóng gói, không thể xóa.");
        }

        var now = DateTime.UtcNow;
        order.IsDeleted = true;
        order.UpdatedDate = now;
        foreach (var x in order.PrePackItems) { x.IsDeleted = true; x.UpdatedDate = now; }
        foreach (var x in order.Materials) { x.IsDeleted = true; x.UpdatedDate = now; }
        foreach (var x in order.Packages) { x.IsDeleted = true; x.UpdatedDate = now; }
        foreach (var x in order.ExecutionLogs) { x.IsDeleted = true; x.UpdatedDate = now; }

        await _context.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PackingOrderDto> GeneratePackagesAsync(ulong id, string currentUser, CancellationToken ct = default)
    {
        var order = await _context.PackingOrders
            .Include(o => o.PrePackItems)
            .Include(o => o.Packages)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
        {
            throw new NotFoundException(nameof(PackingOrder), id);
        }

        if (order.Status == 5)
        {
            throw new BusinessException("Lệnh đóng gói đã bị hủy, không thể sinh danh sách sản phẩm đóng gói.");
        }

        if (order.Packages.Any(p => !p.IsDeleted && p.PackingStatus == 1))
        {
            throw new BusinessException("Đã có sản phẩm ở trạng thái Đã đóng gói, không thể sinh lại danh sách sản phẩm đóng gói.");
        }

        var activePrePack = order.PrePackItems.Where(i => !i.IsDeleted).OrderBy(i => i.SortOrder).ToList();
        if (activePrePack.Count == 0)
        {
            throw new BusinessException("Lệnh đóng gói chưa có dòng Sản phẩm trước đóng gói nào.");
        }

        var settings = await SystemSettingService.ReadPackingSettingsAsync(_context, ct);
        var barcodeConfig = await SystemSettingService.ReadPackingBarcodeConfigAsync(_context, ct);

        string prefix = "RF";
        if (order.FactoryId.HasValue)
        {
            var factoryCode = await _context.Factories
                .AsNoTracking()
                .Where(f => f.Id == order.FactoryId.Value)
                .Select(f => f.FactoryCode)
                .FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(factoryCode)) prefix = factoryCode.Trim();
        }
        else
        {
            var defaultRulePrefix = await _context.PackingNumberingRules
                .AsNoTracking()
                .Where(r => r.IsDefault && (r.IsActive ?? true))
                .Select(r => r.Prefix)
                .FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(defaultRulePrefix)) prefix = defaultRulePrefix.Trim();
        }

        var prodIds = activePrePack.Select(i => i.ProductId).Distinct().ToList();
        var productInfo = await _context.Products
            .AsNoTracking()
            .Where(p => prodIds.Contains(p.Id))
            .Select(p => new { p.Id, p.ProductCode, p.ProductName })
            .ToDictionaryAsync(p => p.Id, ct);

        if (order.Packages.Any(p => !p.IsDeleted && (p.PackingStatus == 1 || p.GoodsReceiptId.HasValue)))
        {
            throw new BusinessException("Không thể sinh lại danh sách gói vì đã có gói được đóng gói hoặc nhập kho.");
        }

        foreach (var old in order.Packages.ToList())
        {
            _context.PackingOrderPackages.Remove(old);
        }

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var seq = 1;

        foreach (var item in activePrePack)
        {
            var stdRate = item.ConversionRate > 0 ? item.ConversionRate : 1m;
            var rowCount = settings.EnableMinMaxConversion && item.MaxPackQty.HasValue && item.MaxPackQty.Value > 0
                ? (int)item.MaxPackQty.Value
                : (int)(item.PlannedPackQty > 0 ? item.PlannedPackQty : Math.Ceiling(item.PrePackQty / stdRate));

            if (rowCount <= 0) rowCount = 1;

            var remainingToAllocate = item.PrePackQty;
            productInfo.TryGetValue(item.ProductId, out var prod);

            for (var i = 0; i < rowCount; i++)
            {
                var allocated = remainingToAllocate >= stdRate
                    ? stdRate
                    : Math.Max(0m, remainingToAllocate);
                remainingToAllocate = Math.Max(0m, remainingToAllocate - allocated);

                var pkgCode = $"{prefix}-{order.OrderNo}-{seq:D4}";
                var pkg = new PackingOrderPackage
                {
                    CreatedDate = now,
                    CreatedBy = actor,
                    PackingOrderId = order.Id,
                    PrePackItemId = item.Id,
                    SequenceNo = seq,
                    PackageCode = pkgCode,
                    ProductId = item.ProductId,
                    PrePackUnitId = item.PrePackUnitId,
                    PackUnitId = item.PackUnitId,
                    LotNo = item.LotNo,
                    ManufactureDate = item.ManufactureDate,
                    ExpiryDate = item.ExpiryDate,
                    ExpectedPrePackQty = allocated,
                    ActualPrePackQty = allocated,
                    PackingStatus = 0,
                    QcStatus = 0,
                    IsPrinted = false,
                    PrintCount = 0,
                };

                pkg.BarcodePayload = BuildPackageBarcodePayload(pkg, order.OrderNo, prod?.ProductCode, prod?.ProductName, barcodeConfig);
                order.Packages.Add(pkg);
                seq++;
            }
        }

        await _context.SaveChangesAsync(ct);
        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<PackingOrderDto> ReallocatePackageQtyAsync(
        ulong id,
        ReallocatePackageQtyRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        if (request.NewActualPrePackQty < 0)
        {
            throw new BusinessException("SL SP trước đóng gói thực tế không được âm.");
        }

        var order = await _context.PackingOrders
            .Include(o => o.PrePackItems)
            .Include(o => o.Packages)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
        {
            throw new NotFoundException(nameof(PackingOrder), id);
        }

        var target = order.Packages.FirstOrDefault(p => !p.IsDeleted && p.Id == request.PackageId);
        if (target is null)
        {
            throw new NotFoundException(nameof(PackingOrderPackage), request.PackageId);
        }

        var parentItem = order.PrePackItems.FirstOrDefault(i => i.Id == target.PrePackItemId);
        if (parentItem is null)
        {
            throw new BusinessException("Không tìm thấy dòng sản phẩm trước đóng gói tương ứng.");
        }

        var settings = await SystemSettingService.ReadPackingSettingsAsync(_context, ct);
        var siblingPackages = order.Packages
            .Where(p => !p.IsDeleted && p.PrePackItemId == parentItem.Id)
            .OrderBy(p => p.SequenceNo)
            .ToList();

        var idx = siblingPackages.FindIndex(p => p.Id == target.Id);
        var priorSum = siblingPackages.Take(idx).Sum(p => p.ActualPrePackQty);
        if (priorSum + request.NewActualPrePackQty > parentItem.PrePackQty)
        {
            throw new BusinessException(
                $"Tổng SL SP trước đóng gói thực tế ({priorSum + request.NewActualPrePackQty:0.####}) không được vượt quá SL SP trước đóng gói ({parentItem.PrePackQty:0.####}).");
        }

        if (settings.EnableMinMaxConversion && request.NewActualPrePackQty > 0)
        {
            var minRate = parentItem.MinConversionRate ?? 0m;
            var maxRate = parentItem.MaxConversionRate ?? decimal.MaxValue;
            if (request.NewActualPrePackQty < minRate || request.NewActualPrePackQty > maxRate)
            {
                // Last partial remainder is allowed only when it consumes all remaining quantity
                var consumesRemainder = Math.Abs((priorSum + request.NewActualPrePackQty) - parentItem.PrePackQty) < 0.0001m;
                if (!consumesRemainder || request.NewActualPrePackQty > maxRate)
                {
                    throw new BusinessException(
                        $"SL SP trước đóng gói thực tế phải nằm trong biên độ cho phép [{minRate:0.##} .. {maxRate:0.##}].");
                }
            }
        }

        target.ActualPrePackQty = request.NewActualPrePackQty;
        target.UpdatedDate = DateTime.UtcNow;
        target.UpdatedBy = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;

        // Re-distribute remaining pre-pack quantity top-down across subsequent packages using standard ConversionRate
        var remaining = Math.Max(0m, parentItem.PrePackQty - (priorSum + request.NewActualPrePackQty));
        var stdRate = parentItem.ConversionRate > 0 ? parentItem.ConversionRate : 1m;
        for (var i = idx + 1; i < siblingPackages.Count; i++)
        {
            var pkg = siblingPackages[i];
            if (pkg.PackingStatus == 1)
            {
                remaining = Math.Max(0m, remaining - pkg.ActualPrePackQty);
                continue;
            }
            var alloc = remaining >= stdRate ? stdRate : remaining;
            pkg.ActualPrePackQty = alloc;
            pkg.UpdatedDate = target.UpdatedDate;
            pkg.UpdatedBy = target.UpdatedBy;
            remaining = Math.Max(0m, remaining - alloc);
        }

        ValidatePackageTotalsAndPolicy(order, settings);

        var barcodeConfig = await SystemSettingService.ReadPackingBarcodeConfigAsync(_context, ct);
        var prod = await _context.Products.AsNoTracking()
            .Where(p => p.Id == target.ProductId)
            .Select(p => new { p.ProductCode, p.ProductName })
            .FirstOrDefaultAsync(ct);

        foreach (var pkg in siblingPackages)
        {
            pkg.BarcodePayload = BuildPackageBarcodePayload(pkg, order.OrderNo, prod?.ProductCode, prod?.ProductName, barcodeConfig);
        }

        await _context.SaveChangesAsync(ct);
        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<PackingOrderDto> RecordResultsAsync(
        ulong id,
        RecordPackingResultsRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        if (request.EmployeeId == 0)
        {
            throw new BusinessException("Nhân viên thực hiện là bắt buộc.");
        }

        if (request.Lines is null || request.Lines.Count == 0)
        {
            throw new BusinessException("Vui lòng chọn hoặc quét ít nhất một mã sản phẩm đóng gói.");
        }

        var order = await _context.PackingOrders
            .Include(o => o.PrePackItems)
            .Include(o => o.Packages)
            .Include(o => o.ExecutionLogs)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
        {
            throw new NotFoundException(nameof(PackingOrder), id);
        }

        if (order.Status == 5)
        {
            throw new BusinessException("Lệnh đóng gói đã bị hủy, không thể ghi nhận kết quả.");
        }

        var settings = await SystemSettingService.ReadPackingSettingsAsync(_context, ct);
        var barcodeConfig = await SystemSettingService.ReadPackingBarcodeConfigAsync(_context, ct);
        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;

        foreach (var line in request.Lines)
        {
            var pkg = ResolvePackageForLine(order.Packages, line, barcodeConfig.Separator);
            if (pkg is null)
            {
                throw new BusinessException($"Không tìm thấy mã đóng gói '{line.PackageCode ?? line.ScanPayload ?? line.PackageId?.ToString()}' trong lệnh '{order.OrderNo}'.");
            }

            if (pkg.GoodsReceiptId.HasValue)
            {
                throw new BusinessException($"Mã đóng gói '{pkg.PackageCode}' đã lập phiếu nhập kho, không thể thay đổi kết quả đóng gói.");
            }

            if (line.ActualPrePackQty.HasValue)
            {
                if (line.ActualPrePackQty.Value < 0)
                {
                    throw new BusinessException($"SL SP trước đóng gói thực tế của mã '{pkg.PackageCode}' không hợp lệ.");
                }
                pkg.ActualPrePackQty = line.ActualPrePackQty.Value;
            }

            var qcResult = line.QcResult == 2 ? 2 : 1;
            pkg.PackingStatus = 1; // Đã đóng gói
            pkg.QcStatus = qcResult;
            pkg.PackedByEmployeeId = request.EmployeeId;
            pkg.PackedAt = now;
            pkg.DurationSeconds = Math.Max(0, request.DurationSeconds);
            pkg.UpdatedDate = now;
            pkg.UpdatedBy = actor;

            order.ExecutionLogs.Add(new PackingExecutionLog
            {
                CreatedDate = now,
                CreatedBy = actor,
                PackingOrderId = order.Id,
                PrePackItemId = pkg.PrePackItemId,
                PackageId = pkg.Id,
                EmployeeId = request.EmployeeId,
                RecordedAt = now,
                DurationSeconds = Math.Max(0, request.DurationSeconds),
                ActualPrePackQty = pkg.ActualPrePackQty,
                QcResult = qcResult,
                ScanPayload = line.ScanPayload?.Trim() ?? pkg.BarcodePayload,
                Remark = line.Remark?.Trim(),
            });
        }

        ValidatePackageTotalsAndPolicy(order, settings);

        var activePkgs = order.Packages.Where(p => !p.IsDeleted).ToList();
        if (activePkgs.Count > 0 && activePkgs.All(p => p.PackingStatus == 1))
        {
            order.Status = 3; // Đã hoàn thành
        }
        else if (activePkgs.Any(p => p.PackingStatus == 1) && order.Status == 1)
        {
            order.Status = 2; // Đang thực hiện
        }

        order.UpdatedDate = now;
        order.UpdatedBy = actor;

        await _context.SaveChangesAsync(ct);
        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<PackingOrderDto> MarkPackagesPrintedAsync(
        ulong id,
        MarkPackagesPrintedRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        var ids = (request.PackageIds ?? new List<ulong>()).Distinct().ToHashSet();
        if (ids.Count == 0)
        {
            throw new BusinessException("Vui lòng chọn ít nhất một mã đóng gói để in tem.");
        }

        var order = await _context.PackingOrders
            .Include(o => o.Packages)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
        {
            throw new NotFoundException(nameof(PackingOrder), id);
        }

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;

        foreach (var pkg in order.Packages.Where(p => !p.IsDeleted && ids.Contains(p.Id)))
        {
            pkg.IsPrinted = true;
            pkg.PrintedAt = now;
            pkg.PrintCount += 1;
            pkg.UpdatedDate = now;
            pkg.UpdatedBy = actor;
        }

        await _context.SaveChangesAsync(ct);
        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<PackingOrderPackageDto?> LookupPackageByPayloadAsync(string rawPayload, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawPayload)) return null;

        var trimmed = rawPayload.Trim();
        var config = await SystemSettingService.ReadPackingBarcodeConfigAsync(_context, ct);
        var tokens = string.IsNullOrEmpty(config.Separator)
            ? new List<string> { trimmed }
            : trimmed.Split(config.Separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();

        var pkg = await _context.PackingOrderPackages
            .AsNoTracking()
            .FirstOrDefaultAsync(p => tokens.Contains(p.PackageCode) || p.BarcodePayload == trimmed, ct);

        if (pkg is null) return null;

        var prod = await _context.Products.AsNoTracking()
            .Where(p => p.Id == pkg.ProductId)
            .Select(p => new { p.ProductCode, p.ProductName })
            .FirstOrDefaultAsync(ct);

        return new PackingOrderPackageDto
        {
            Id = pkg.Id,
            PackingOrderId = pkg.PackingOrderId,
            PrePackItemId = pkg.PrePackItemId,
            SequenceNo = pkg.SequenceNo,
            PackageCode = pkg.PackageCode,
            BarcodePayload = pkg.BarcodePayload,
            ProductId = pkg.ProductId,
            ProductCode = prod?.ProductCode,
            ProductName = prod?.ProductName,
            PrePackUnitId = pkg.PrePackUnitId,
            PackUnitId = pkg.PackUnitId,
            LotNo = pkg.LotNo,
            ManufactureDate = pkg.ManufactureDate,
            ExpiryDate = pkg.ExpiryDate,
            ExpectedPrePackQty = pkg.ExpectedPrePackQty,
            ActualPrePackQty = pkg.ActualPrePackQty,
            PackingStatus = pkg.PackingStatus,
            QcStatus = pkg.QcStatus,
            IsPrinted = pkg.IsPrinted,
            PrintedAt = pkg.PrintedAt,
            PrintCount = pkg.PrintCount,
            PackedByEmployeeId = pkg.PackedByEmployeeId,
            PackedAt = pkg.PackedAt,
            DurationSeconds = pkg.DurationSeconds,
            GoodsReceiptId = pkg.GoodsReceiptId,
        };
    }

    public async Task<PackingWarehouseDocCreatedDto> CreateGoodsIssueAsync(
        ulong id,
        CreatePackingGoodsIssueRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        if (request.WarehouseId == 0)
        {
            throw new BusinessException("Vui lòng chọn kho xuất vật tư.");
        }

        var order = await _context.PackingOrders
            .Include(o => o.Materials)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
        {
            throw new NotFoundException(nameof(PackingOrder), id);
        }
        if (order.Status == 5)
        {
            throw new BusinessException("Lệnh đóng gói đã bị hủy, không thể tạo yêu cầu xuất vật tư.");
        }

        var pendingMats = order.Materials
            .Where(m => !m.IsDeleted && m.RequiredQty - m.IssuedQty > 0.0001m)
            .ToList();

        if (pendingMats.Count == 0)
        {
            throw new BusinessException("Tất cả vật tư đóng gói đã được lập yêu cầu xuất hoặc SL cần = 0.");
        }

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var issuePrefix = $"YCVT-{order.OrderNo}-";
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
            IssueType = 2, // Production Material Issue
            WarehouseId = (long)request.WarehouseId,
            ReferenceType = "PACKING_ORDER",
            ReferenceId = (long)order.Id,
            IssueDate = now.Date,
            RequestDate = now.Date,
            RequiredDate = request.RequiredDate?.Date ?? order.DueDate,
            FactoryId = (long?)order.FactoryId,
            ProductionOrderId = (long?)order.ProductionOrderId,
            Status = 1, // Draft / Submitted request
            Remark = string.IsNullOrWhiteSpace(request.Remark) ? $"Xuất vật tư đóng gói cho {order.OrderNo}" : request.Remark.Trim(),
        };

        _context.GoodsIssues.Add(issue);
        await _context.SaveChangesAsync(ct);

        decimal totalQty = 0;
        var details = new List<GoodsIssueDetail>();
        foreach (var mat in pendingMats)
        {
            var reqQty = mat.RequiredQty - mat.IssuedQty;
            totalQty += reqQty;
            details.Add(new GoodsIssueDetail
            {
                CreatedDate = now,
                CreatedBy = actor,
                GoodsIssueId = (long)issue.Id,
                ProductId = (long)mat.MaterialProductId,
                UnitId = (long?)mat.UnitId,
                LotNo = mat.LotNo,
                Quantity = reqQty,
                RequestedQty = reqQty,
                ApprovedQty = 0m,
                Remark = mat.Remark,
            });
            mat.IssuedQty = mat.RequiredQty;
            mat.UpdatedDate = now;
            mat.UpdatedBy = actor;
        }

        _context.GoodsIssueDetails.AddRange(details);
        AppendReference(order, "GOODS_ISSUE", issueNo, issue.Id);
        order.UpdatedDate = now;
        order.UpdatedBy = actor;

        await _context.SaveChangesAsync(ct);

        return new PackingWarehouseDocCreatedDto
        {
            DocumentId = issue.Id,
            DocumentNo = issueNo,
            LineCount = details.Count,
            TotalQuantity = totalQty,
        };
    }

    public async Task<PackingWarehouseDocCreatedDto> CreateGoodsReceiptAsync(
        ulong id,
        CreatePackingGoodsReceiptRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        if (request.WarehouseId == 0)
        {
            throw new BusinessException("Vui lòng chọn kho nhập thành phẩm.");
        }

        var order = await _context.PackingOrders
            .Include(o => o.Packages)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
        {
            throw new NotFoundException(nameof(PackingOrder), id);
        }
        if (order.Status == 5)
        {
            throw new BusinessException("Lệnh đóng gói đã bị hủy, không thể tạo phiếu nhập kho.");
        }

        var eligiblePackages = order.Packages
            .Where(p => !p.IsDeleted && p.PackingStatus == 1 && p.QcStatus != 2 && !p.GoodsReceiptId.HasValue)
            .ToList();

        if (eligiblePackages.Count == 0)
        {
            throw new BusinessException("Không có sản phẩm đã đóng gói (Đạt) nào chưa lập yêu cầu nhập kho.");
        }

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var rcPrefix = $"PNK-{order.OrderNo}-";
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
            ReferenceType = "PACKING_ORDER",
            ReferenceId = (long)order.Id,
            ReceiptDate = (request.ReceiptDate ?? now).Date,
            ReceiptType = 2, // Production
            Status = 1, // Draft
            Remark = string.IsNullOrWhiteSpace(request.Remark) ? $"Nhập kho thành phẩm sau đóng gói {order.OrderNo}" : request.Remark.Trim(),
        };

        _context.GoodsReceipts.Add(receipt);
        await _context.SaveChangesAsync(ct);

        var fallbackProdIds = eligiblePackages.Where(p => !p.PackUnitId.HasValue && !p.PrePackUnitId.HasValue)
            .Select(p => p.ProductId).Distinct().ToList();
        var fallbackUnits = fallbackProdIds.Count > 0
            ? await _context.Products.AsNoTracking().Where(p => fallbackProdIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => (ulong)(p.DefaultUnitId ?? 0), ct)
            : new Dictionary<ulong, ulong>();

        var groupedLines = eligiblePackages
            .GroupBy(p => new
            {
                p.ProductId,
                UnitId = p.PackUnitId ?? p.PrePackUnitId ?? fallbackUnits.GetValueOrDefault(p.ProductId),
                LotNo = p.LotNo ?? string.Empty,
                p.ExpiryDate,
            })
            .ToList();

        decimal totalQty = 0;
        var details = new List<GoodsReceiptDetail>();
        foreach (var grp in groupedLines)
        {
            var packCount = (decimal)grp.Count();
            totalQty += packCount;
            details.Add(new GoodsReceiptDetail
            {
                CreatedDate = now,
                CreatedBy = actor,
                GoodsReceiptId = (long)receipt.Id,
                ProductId = (long)grp.Key.ProductId,
                UnitId = (long)grp.Key.UnitId,
                LotNo = string.IsNullOrEmpty(grp.Key.LotNo) ? null : grp.Key.LotNo,
                ExpireDate = grp.Key.ExpiryDate,
                Quantity = packCount,
                ReceivedQty = packCount,
                Remark = $"Từ {order.OrderNo} ({grp.Count()} đơn vị đóng gói)",
            });
        }

        _context.GoodsReceiptDetails.AddRange(details);
        foreach (var pkg in eligiblePackages)
        {
            pkg.GoodsReceiptId = receipt.Id;
            pkg.UpdatedDate = now;
            pkg.UpdatedBy = actor;
        }

        AppendReference(order, "GOODS_RECEIPT", receiptNo, receipt.Id);
        order.UpdatedDate = now;
        order.UpdatedBy = actor;
        await _context.SaveChangesAsync(ct);

        return new PackingWarehouseDocCreatedDto
        {
            DocumentId = receipt.Id,
            DocumentNo = receiptNo,
            LineCount = details.Count,
            TotalQuantity = totalQty,
        };
    }

    public async Task<byte[]> ExportExcelAsync(PackingOrderFilterDto? filter = null, CancellationToken ct = default)
    {
        var orders = await GetAllAsync(filter, ct);

        using var wb = new XLWorkbook();
        QualityExcelExportHelper.AddTableSheet(
            wb,
            "Lệnh đóng gói",
            new (string, Func<PackingOrderDto, object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Số lệnh đóng gói", o => o.OrderNo, null),
                ("Ngày lập", o => o.OrderDate, XLAlignmentHorizontalValues.Center),
                ("Đơn vị thực hiện", o => o.FactoryName ?? "", null),
                ("Lệnh SX nguồn", o => o.ProductionOrderNo ?? "", null),
                ("Trạng thái", o => StatusLabel(o.Status), XLAlignmentHorizontalValues.Center),
                ("Tiến độ (%)", o => o.OverallProgressPercent, XLAlignmentHorizontalValues.Right),
                ("SL SP đóng gói", o => o.TotalPackages, XLAlignmentHorizontalValues.Right),
                ("SL đã đóng gói", o => o.PackedPackages, XLAlignmentHorizontalValues.Right),
                ("SL đạt", o => o.PassedPackages, XLAlignmentHorizontalValues.Right),
                ("SL lỗi", o => o.FailedPackages, XLAlignmentHorizontalValues.Right),
                ("Hạn đóng gói", o => o.DueDate, XLAlignmentHorizontalValues.Center),
            },
            orders);

        var prePacks = orders.SelectMany(o => o.PrePackItems.Select(p => (o.OrderNo, Item: p))).ToList();
        QualityExcelExportHelper.AddTableSheet(
            wb,
            "SP trước đóng gói",
            new (string, Func<(string OrderNo, PackingOrderPrePackItemDto Item), object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Số lệnh đóng gói", x => x.OrderNo, null),
                ("Mã sản phẩm", x => x.Item.ProductCode ?? "", null),
                ("Tên sản phẩm", x => x.Item.ProductName ?? "", null),
                ("Số lô", x => x.Item.LotNo ?? "", null),
                ("ĐVT trước ĐG", x => x.Item.PrePackUnitName ?? "", null),
                ("SL SP trước ĐG", x => x.Item.PrePackQty, XLAlignmentHorizontalValues.Right),
                ("BOM đóng gói", x => x.Item.PackingBomCode ?? "", null),
                ("ĐVT đóng gói", x => x.Item.PackUnitName ?? "", null),
                ("Tỷ lệ chuyển đổi", x => x.Item.ConversionRate, XLAlignmentHorizontalValues.Right),
                ("SL SP đóng gói", x => x.Item.PlannedPackQty, XLAlignmentHorizontalValues.Right),
            },
            prePacks);

        var pkgs = orders.SelectMany(o => o.Packages.Select(p => (o.OrderNo, Pkg: p))).ToList();
        QualityExcelExportHelper.AddTableSheet(
            wb,
            "Sản phẩm đóng gói",
            new (string, Func<(string OrderNo, PackingOrderPackageDto Pkg), object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Số lệnh đóng gói", x => x.OrderNo, null),
                ("Mã định danh", x => x.Pkg.PackageCode, null),
                ("Mã sản phẩm", x => x.Pkg.ProductCode ?? "", null),
                ("Số lô", x => x.Pkg.LotNo ?? "", null),
                ("SL SP trước ĐG thực tế", x => x.Pkg.ActualPrePackQty, XLAlignmentHorizontalValues.Right),
                ("Trạng thái ĐG", x => x.Pkg.PackingStatus == 1 ? "Đã đóng gói" : "Chưa đóng gói", XLAlignmentHorizontalValues.Center),
                ("Chất lượng", x => x.Pkg.QcStatus == 1 ? "Đạt" : x.Pkg.QcStatus == 2 ? "Lỗi" : "Chưa đánh giá", XLAlignmentHorizontalValues.Center),
                ("Trạng thái in tem", x => x.Pkg.IsPrinted ? "Đã in" : "Chưa in", XLAlignmentHorizontalValues.Center),
            },
            pkgs);

        return QualityExcelExportHelper.ToBytes(wb);
    }

    private IQueryable<PackingOrder> BuildFilteredQuery(PackingOrderFilterDto? filter, bool includeStatus)
    {
        var query = _context.PackingOrders.AsNoTracking().AsQueryable();

        if (includeStatus && filter?.Status is > 0)
        {
            query = query.Where(o => o.Status == filter.Status.Value);
        }

        if (filter?.FactoryId is > 0)
        {
            query = query.Where(o => o.FactoryId == filter.FactoryId.Value);
        }

        if (filter?.FromDate.HasValue == true)
        {
            var from = filter.FromDate.Value.Date;
            query = query.Where(o => o.OrderDate >= from);
        }

        if (filter?.ToDate.HasValue == true)
        {
            var to = filter.ToDate.Value.Date;
            query = query.Where(o => o.OrderDate <= to);
        }

        return query;
    }

    private async Task ValidateOrderRequestAsync(SavePackingOrderRequest request, CancellationToken ct)
    {
        if (request.PrePackItems is null || request.PrePackItems.Count == 0)
        {
            throw new BusinessException("Lệnh đóng gói phải có ít nhất một dòng Sản phẩm trước đóng gói.");
        }

        foreach (var item in request.PrePackItems)
        {
            if (item.ProductId == 0 || item.PrePackUnitId == 0)
            {
                throw new BusinessException("Sản phẩm và ĐVT trước đóng gói là bắt buộc trên mỗi dòng.");
            }
            if (item.PrePackQty <= 0)
            {
                throw new BusinessException("Số lượng SP trước đóng gói phải lớn hơn 0.");
            }
            if (item.ConversionRate < 0)
            {
                throw new BusinessException("Tỷ lệ chuyển đổi không được âm.");
            }
            if (item.MinConversionRate is > 0 && item.MaxConversionRate is > 0 && item.MinConversionRate > item.MaxConversionRate)
            {
                throw new BusinessException("Tỷ lệ chuyển đổi tối thiểu không được lớn hơn tỷ lệ tối đa.");
            }
            if (!await _context.Products.AnyAsync(p => p.Id == item.ProductId, ct))
            {
                throw new BusinessException($"Không tìm thấy sản phẩm #{item.ProductId}.");
            }
        }
    }

    private async Task<Dictionary<ulong, PackingBom>> LoadBomMapAsync(IEnumerable<SavePackingOrderPrePackItemRequest> items, CancellationToken ct)
    {
        var explicitIds = items.Where(i => i.PackingBomId is > 0).Select(i => i.PackingBomId!.Value).Distinct().ToList();
        var prodIds = items.Select(i => i.ProductId).Distinct().ToList();

        var boms = await _context.PackingBoms
            .AsNoTracking()
            .Include(b => b.Materials)
            .Where(b => explicitIds.Contains(b.Id) || (prodIds.Contains(b.ProductId) && b.IsActive))
            .ToListAsync(ct);

        return boms.ToDictionary(b => b.Id);
    }

    private static (List<PackingOrderPrePackItem> PrePackItems, List<PackingOrderMaterial> Materials) BuildOrderPrePackAndMaterials(
        SavePackingOrderRequest request,
        Dictionary<ulong, PackingBom> bomMap,
        PackingSettingsDto settings,
        string actor,
        DateTime now)
    {
        var prePackEntities = new List<PackingOrderPrePackItem>();
        var materials = new List<PackingOrderMaterial>();
        var activeBoms = bomMap.Values.ToList();

        var sort = 1;
        foreach (var reqItem in request.PrePackItems)
        {
            PackingBom? bom = null;
            if (reqItem.PackingBomId is > 0 && bomMap.TryGetValue(reqItem.PackingBomId.Value, out var explicitBom))
            {
                bom = explicitBom;
            }
            else
            {
                bom = activeBoms
                    .Where(b => b.ProductId == reqItem.ProductId && b.PrePackUnitId == reqItem.PrePackUnitId && b.IsActive)
                    .OrderByDescending(b => b.IsDefault)
                    .FirstOrDefault()
                    ?? activeBoms.Where(b => b.ProductId == reqItem.ProductId && b.IsActive)
                        .OrderByDescending(b => b.IsDefault)
                        .FirstOrDefault();
            }

            var convRate = reqItem.ConversionRate > 0
                ? reqItem.ConversionRate
                : (bom?.ConversionRate > 0 ? bom.ConversionRate : 1m);

            var minRate = reqItem.MinConversionRate ?? bom?.MinConversionRate;
            var maxRate = reqItem.MaxConversionRate ?? bom?.MaxConversionRate;

            var plannedPack = Math.Ceiling(reqItem.PrePackQty / convRate);
            decimal? minPack = settings.EnableMinMaxConversion && maxRate is > 0
                ? Math.Ceiling(reqItem.PrePackQty / maxRate.Value)
                : null;
            decimal? maxPack = settings.EnableMinMaxConversion && minRate is > 0
                ? Math.Ceiling(reqItem.PrePackQty / minRate.Value)
                : null;

            var itemEntity = new PackingOrderPrePackItem
            {
                CreatedDate = now,
                CreatedBy = actor,
                SourceProductionOrderId = reqItem.SourceProductionOrderId,
                SourceProductionOrderNo = reqItem.SourceProductionOrderNo?.Trim(),
                ProductId = reqItem.ProductId,
                PrePackUnitId = reqItem.PrePackUnitId,
                LotNo = reqItem.LotNo?.Trim(),
                ManufactureDate = reqItem.ManufactureDate?.Date,
                ExpiryDate = reqItem.ExpiryDate?.Date,
                PrePackQty = reqItem.PrePackQty,
                PackingBomId = bom?.Id ?? reqItem.PackingBomId,
                PackUnitId = reqItem.PackUnitId ?? bom?.PackUnitId,
                ConversionRate = convRate,
                MinConversionRate = minRate,
                MaxConversionRate = maxRate,
                PlannedPackQty = plannedPack,
                MinPackQty = minPack,
                MaxPackQty = maxPack,
                SortOrder = reqItem.SortOrder > 0 ? reqItem.SortOrder : sort++,
            };

            prePackEntities.Add(itemEntity);

            if (request.Materials is null && bom != null)
            {
                var matSort = 1;
                foreach (var bm in bom.Materials.Where(m => !m.IsDeleted).OrderBy(m => m.SortOrder))
                {
                    var stdQty = Math.Round(bm.QuantityPerPack * plannedPack, 4);
                    var wasteQty = Math.Round((stdQty * bm.WastageRatePercent / 100m) + bm.FixedWastage, 4);
                    materials.Add(new PackingOrderMaterial
                    {
                        CreatedDate = now,
                        CreatedBy = actor,
                        SourceProductId = itemEntity.ProductId,
                        LotNo = itemEntity.LotNo,
                        ManufactureDate = itemEntity.ManufactureDate,
                        ExpiryDate = itemEntity.ExpiryDate,
                        MaterialProductId = bm.MaterialProductId,
                        UnitId = bm.UnitId,
                        BomRatePerPack = bm.QuantityPerPack,
                        FixedWastage = bm.FixedWastage,
                        WastageRatePercent = bm.WastageRatePercent,
                        StandardQty = stdQty,
                        WastageQty = wasteQty,
                        RequiredQty = stdQty + wasteQty,
                        IssuedQty = 0m,
                        SortOrder = matSort++,
                        Remark = bm.Remark,
                    });
                }
            }
        }

        if (request.Materials is { Count: > 0 })
        {
            var matSort = 1;
            foreach (var rm in request.Materials)
            {
                materials.Add(new PackingOrderMaterial
                {
                    CreatedDate = now,
                    CreatedBy = actor,
                    SourceProductId = rm.SourceProductId,
                    LotNo = rm.LotNo?.Trim(),
                    ManufactureDate = rm.ManufactureDate?.Date,
                    ExpiryDate = rm.ExpiryDate?.Date,
                    MaterialProductId = rm.MaterialProductId,
                    UnitId = rm.UnitId,
                    BomRatePerPack = rm.BomRatePerPack,
                    FixedWastage = rm.FixedWastage,
                    WastageRatePercent = rm.WastageRatePercent,
                    StandardQty = rm.StandardQty,
                    WastageQty = rm.WastageQty,
                    RequiredQty = rm.RequiredQty > 0 ? rm.RequiredQty : rm.StandardQty + rm.WastageQty,
                    IssuedQty = 0m,
                    SortOrder = matSort++,
                    Remark = rm.Remark?.Trim(),
                });
            }
        }

        return (prePackEntities, materials);
    }

    private static List<string> ValidatePackageTotalsAndPolicy(PackingOrder order, PackingSettingsDto settings)
    {
        var warnings = new List<string>();
        foreach (var item in order.PrePackItems.Where(i => !i.IsDeleted))
        {
            var pkgs = order.Packages.Where(p => !p.IsDeleted && p.PrePackItemId == item.Id).OrderBy(p => p.SequenceNo).ToList();
            if (pkgs.Count == 0) continue;

            if (pkgs.Any(p => p.ActualPrePackQty < 0))
            {
                throw new BusinessException("SL SP trước đóng gói thực tế không được âm.");
            }

            var totalActual = pkgs.Sum(p => p.ActualPrePackQty);
            if (totalActual > item.PrePackQty + 0.0001m)
            {
                throw new BusinessException(
                    $"Tổng SL SP trước đóng gói thực tế ({totalActual:0.####}) vượt quá SL SP trước đóng gói ({item.PrePackQty:0.####}).");
            }

            if (settings.EnableMinMaxConversion)
            {
                foreach (var p in pkgs.Where(x => x.ActualPrePackQty > 0))
                {
                    if (item.MaxConversionRate is > 0 && p.ActualPrePackQty > item.MaxConversionRate.Value + 0.0001m)
                    {
                        throw new BusinessException(
                            $"Mã '{p.PackageCode}': SL SP trước ĐG thực tế ({p.ActualPrePackQty:0.####}) vượt ngưỡng tối đa ({item.MaxConversionRate.Value:0.####}).");
                    }
                    if (item.MinConversionRate is > 0 &&
                        p.ActualPrePackQty < item.MinConversionRate.Value - 0.0001m &&
                        Math.Abs(p.ActualPrePackQty - p.ExpectedPrePackQty) > 0.0001m)
                    {
                        throw new BusinessException(
                            $"Mã '{p.PackageCode}': SL SP trước ĐG thực tế ({p.ActualPrePackQty:0.####}) nhỏ hơn ngưỡng tối thiểu ({item.MinConversionRate.Value:0.####}).");
                    }
                }

                var differsFromStd = pkgs.Any(p =>
                    p.ActualPrePackQty > 0 &&
                    Math.Abs(p.ActualPrePackQty - item.ConversionRate) > 0.0001m &&
                    Math.Abs(p.ActualPrePackQty - p.ExpectedPrePackQty) > 0.0001m);

                if (differsFromStd)
                {
                    var msg = $"SL SP trước đóng gói thực tế khác với tỷ lệ chuyển đổi chuẩn ({item.ConversionRate:0.##}) trên BOM.";
                    if (string.Equals(settings.PrePackQtyVariancePolicy, PackingQtyVariancePolicies.WarnAndBlock, StringComparison.Ordinal))
                    {
                        throw new BusinessException(msg);
                    }
                    if (string.Equals(settings.PrePackQtyVariancePolicy, PackingQtyVariancePolicies.WarnAndAllow, StringComparison.Ordinal))
                    {
                        warnings.Add(msg);
                    }
                }
            }
        }

        return warnings;
    }

    private static PackingOrderPackage? ResolvePackageForLine(
        IEnumerable<PackingOrderPackage> packages,
        RecordPackingResultLineRequest line,
        string separator)
    {
        var active = packages.Where(p => !p.IsDeleted).ToList();
        if (line.PackageId is > 0)
        {
            return active.FirstOrDefault(p => p.Id == line.PackageId.Value);
        }

        var raw = line.PackageCode?.Trim() ?? line.ScanPayload?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(raw)) return null;

        var parts = string.IsNullOrEmpty(separator)
            ? new[] { raw }
            : raw.Split(separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        return active.FirstOrDefault(p =>
            parts.Any(part => string.Equals(p.PackageCode, part, StringComparison.OrdinalIgnoreCase)) ||
            string.Equals(p.BarcodePayload, raw, StringComparison.OrdinalIgnoreCase));
    }

    private static string ExtractPackageCode(string raw, string separator)
    {
        if (string.IsNullOrEmpty(separator) || !raw.Contains(separator))
        {
            return raw;
        }
        var parts = raw.Split(separator, StringSplitOptions.TrimEntries);
        return parts.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p)) ?? raw;
    }

    private static string BuildPackageBarcodePayload(
        PackingOrderPackage pkg,
        string orderNo,
        string? productCode,
        string? productName,
        PackingBarcodeConfigDto config)
    {
        var values = new List<string>();
        foreach (var field in config.Fields)
        {
            var val = field switch
            {
                PackingBarcodeFieldKeys.PackageCode => pkg.PackageCode,
                PackingBarcodeFieldKeys.PackingOrderNo => orderNo,
                PackingBarcodeFieldKeys.ProductCode => productCode ?? pkg.ProductId.ToString(),
                PackingBarcodeFieldKeys.ProductName => productName ?? string.Empty,
                PackingBarcodeFieldKeys.LotNo => pkg.LotNo ?? string.Empty,
                PackingBarcodeFieldKeys.ActualPrePackQty => pkg.ActualPrePackQty.ToString("0.####"),
                PackingBarcodeFieldKeys.ExpiryDate => pkg.ExpiryDate?.ToString("yyyy-MM-dd") ?? string.Empty,
                PackingBarcodeFieldKeys.ManufactureDate => pkg.ManufactureDate?.ToString("yyyy-MM-dd") ?? string.Empty,
                _ => string.Empty,
            };
            values.Add(val);
        }

        return string.Join(config.Separator ?? "|", values);
    }

    private static void AppendReference(PackingOrder order, string docType, string docNo, ulong docId)
    {
        var refs = ParseReferences(order.ReferencesJson);
        if (!refs.Any(r => r.DocType == docType && r.DocNo == docNo))
        {
            refs.Add(new PackingReferenceDto { DocType = docType, DocNo = docNo, DocId = docId });
            order.ReferencesJson = JsonSerializer.Serialize(refs);
        }
    }

    private static List<PackingReferenceDto> ParseReferences(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<PackingReferenceDto>();
        try
        {
            return JsonSerializer.Deserialize<List<PackingReferenceDto>>(json) ?? new List<PackingReferenceDto>();
        }
        catch
        {
            return new List<PackingReferenceDto>();
        }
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

    private async Task<List<PackingOrderDto>> HydrateDtosAsync(List<PackingOrder> orders, bool includeLogs, CancellationToken ct)
    {
        if (orders.Count == 0) return new List<PackingOrderDto>();

        var settings = await SystemSettingService.ReadPackingSettingsAsync(_context, ct);
        var factoryIds = orders.Where(o => o.FactoryId.HasValue).Select(o => o.FactoryId!.Value).Distinct().ToList();
        var empIds = orders.Where(o => o.AssigneeEmployeeId.HasValue).Select(o => o.AssigneeEmployeeId!.Value)
            .Concat(orders.SelectMany(o => o.Packages).Where(p => p.PackedByEmployeeId.HasValue).Select(p => p.PackedByEmployeeId!.Value))
            .Concat(orders.SelectMany(o => o.ExecutionLogs).Select(l => l.EmployeeId))
            .Distinct()
            .ToList();

        var prodIds = orders.SelectMany(o => o.PrePackItems).Select(i => i.ProductId)
            .Concat(orders.SelectMany(o => o.Materials).Select(m => m.MaterialProductId))
            .Concat(orders.SelectMany(o => o.Materials).Where(m => m.SourceProductId.HasValue).Select(m => m.SourceProductId!.Value))
            .Distinct()
            .ToList();

        var unitIds = orders.SelectMany(o => o.PrePackItems).SelectMany(i => new[] { i.PrePackUnitId, i.PackUnitId ?? 0 })
            .Concat(orders.SelectMany(o => o.Materials).Where(m => m.UnitId.HasValue).Select(m => m.UnitId!.Value))
            .Where(x => x > 0)
            .Distinct()
            .ToList();

        var bomIds = orders.SelectMany(o => o.PrePackItems).Where(i => i.PackingBomId.HasValue).Select(i => i.PackingBomId!.Value).Distinct().ToList();

        var factories = await _context.Factories.AsNoTracking()
            .Where(f => factoryIds.Contains(f.Id))
            .Select(f => new { f.Id, f.FactoryCode, f.FactoryName })
            .ToDictionaryAsync(f => f.Id, ct);

        var employees = await _context.Employees.AsNoTracking()
            .Where(e => empIds.Contains(e.Id))
            .Select(e => new { e.Id, Name = e.FullName ?? e.EmployeeCode })
            .ToDictionaryAsync(e => e.Id, ct);

        var products = await _context.Products.AsNoTracking()
            .Where(p => prodIds.Contains(p.Id))
            .Select(p => new { p.Id, p.ProductCode, p.ProductName })
            .ToDictionaryAsync(p => p.Id, ct);

        var units = await _context.Units.AsNoTracking()
            .Where(u => unitIds.Contains(u.Id))
            .Select(u => new { u.Id, u.UnitName })
            .ToDictionaryAsync(u => u.Id, ct);

        var boms = await _context.PackingBoms.AsNoTracking()
            .Where(b => bomIds.Contains(b.Id))
            .Select(b => new { b.Id, b.BomCode })
            .ToDictionaryAsync(b => b.Id, ct);

        return orders.Select(o =>
        {
            factories.TryGetValue(o.FactoryId ?? 0, out var fac);
            employees.TryGetValue(o.AssigneeEmployeeId ?? 0, out var assignee);

            var activePkgs = o.Packages.Where(p => !p.IsDeleted).OrderBy(p => p.SequenceNo).ToList();
            var totalPkgs = activePkgs.Count;
            var packedPkgs = activePkgs.Count(p => p.PackingStatus == 1);
            var passedPkgs = activePkgs.Count(p => p.PackingStatus == 1 && p.QcStatus == 1);
            var failedPkgs = activePkgs.Count(p => p.PackingStatus == 1 && p.QcStatus == 2);
            var printedPkgs = activePkgs.Count(p => p.IsPrinted);

            var pkgDtos = activePkgs.Select(p =>
            {
                products.TryGetValue(p.ProductId, out var pr);
                units.TryGetValue(p.PrePackUnitId ?? 0, out var preU);
                units.TryGetValue(p.PackUnitId ?? 0, out var pkU);
                employees.TryGetValue(p.PackedByEmployeeId ?? 0, out var emp);

                return new PackingOrderPackageDto
                {
                    Id = p.Id,
                    PackingOrderId = p.PackingOrderId,
                    PrePackItemId = p.PrePackItemId,
                    SequenceNo = p.SequenceNo,
                    PackageCode = p.PackageCode,
                    BarcodePayload = p.BarcodePayload,
                    ProductId = p.ProductId,
                    ProductCode = pr?.ProductCode,
                    ProductName = pr?.ProductName,
                    PrePackUnitId = p.PrePackUnitId,
                    PrePackUnitName = preU?.UnitName,
                    PackUnitId = p.PackUnitId,
                    PackUnitName = pkU?.UnitName,
                    LotNo = p.LotNo,
                    ManufactureDate = p.ManufactureDate,
                    ExpiryDate = p.ExpiryDate,
                    ExpectedPrePackQty = p.ExpectedPrePackQty,
                    ActualPrePackQty = p.ActualPrePackQty,
                    PackingStatus = p.PackingStatus,
                    QcStatus = p.QcStatus,
                    IsPrinted = p.IsPrinted,
                    PrintedAt = p.PrintedAt,
                    PrintCount = p.PrintCount,
                    PackedByEmployeeId = p.PackedByEmployeeId,
                    PackedByEmployeeName = emp?.Name,
                    PackedAt = p.PackedAt,
                    DurationSeconds = p.DurationSeconds,
                    GoodsReceiptId = p.GoodsReceiptId,
                };
            }).ToList();

            var pkgCodeMap = pkgDtos.ToDictionary(p => p.Id, p => p.PackageCode);

            var logs = includeLogs
                ? o.ExecutionLogs.Where(l => !l.IsDeleted).OrderByDescending(l => l.RecordedAt).Select(l =>
                {
                    employees.TryGetValue(l.EmployeeId, out var emp);
                    pkgCodeMap.TryGetValue(l.PackageId, out var pCode);
                    return new PackingExecutionLogDto
                    {
                        Id = l.Id,
                        PackingOrderId = l.PackingOrderId,
                        PrePackItemId = l.PrePackItemId,
                        PackageId = l.PackageId,
                        PackageCode = pCode,
                        EmployeeId = l.EmployeeId,
                        EmployeeName = emp?.Name,
                        RecordedAt = l.RecordedAt,
                        DurationSeconds = l.DurationSeconds,
                        ActualPrePackQty = l.ActualPrePackQty,
                        QcResult = l.QcResult,
                        ScanPayload = l.ScanPayload,
                        Remark = l.Remark,
                    };
                }).ToList()
                : new List<PackingExecutionLogDto>();

            var empProgress = includeLogs
                ? activePkgs
                    .Where(p => p.PackingStatus == 1 && p.PackedByEmployeeId.HasValue)
                    .GroupBy(p => p.PackedByEmployeeId!.Value)
                    .Select(g =>
                    {
                        employees.TryGetValue(g.Key, out var emp);
                        var empLogs = logs.Where(l => l.EmployeeId == g.Key).ToList();
                        return new PackingEmployeeProgressDto
                        {
                            EmployeeId = g.Key,
                            EmployeeName = emp?.Name ?? $"#{g.Key}",
                            PackedPackageCount = g.Count(),
                            PassCount = g.Count(p => p.QcStatus == 1),
                            FailCount = g.Count(p => p.QcStatus == 2),
                            ActualPrePackTotal = g.Sum(p => p.ActualPrePackQty),
                            TotalDurationSeconds = empLogs
                                .GroupBy(l => l.RecordedAt)
                                .Sum(batch => batch.Max(x => x.DurationSeconds)),
                        };
                    })
                    .ToList()
                : new List<PackingEmployeeProgressDto>();

            var warnings = new List<string>();
            if (settings.EnableMinMaxConversion && string.Equals(settings.PrePackQtyVariancePolicy, PackingQtyVariancePolicies.WarnAndAllow, StringComparison.Ordinal))
            {
                foreach (var item in o.PrePackItems.Where(i => !i.IsDeleted))
                {
                    var itemPkgs = activePkgs.Where(p => p.PrePackItemId == item.Id).ToList();
                    if (itemPkgs.Any(p =>
                        p.ActualPrePackQty > 0 &&
                        Math.Abs(p.ActualPrePackQty - item.ConversionRate) > 0.0001m &&
                        Math.Abs(p.ActualPrePackQty - p.ExpectedPrePackQty) > 0.0001m))
                    {
                        warnings.Add($"Sản phẩm '{products.GetValueOrDefault(item.ProductId)?.ProductCode}' có SL SP trước đóng gói thực tế khác tỷ lệ chuẩn ({item.ConversionRate:0.##}).");
                    }
                }
            }

            return new PackingOrderDto
            {
                Id = o.Id,
                OrderNo = o.OrderNo,
                OrderDate = o.OrderDate,
                SourceType = o.SourceType,
                ProductionOrderId = o.ProductionOrderId,
                ProductionOrderNo = o.ProductionOrderNo,
                FactoryId = o.FactoryId,
                FactoryCode = fac?.FactoryCode,
                FactoryName = fac?.FactoryName,
                AssigneeEmployeeId = o.AssigneeEmployeeId,
                AssigneeEmployeeName = assignee?.Name,
                DurationMinutes = o.DurationMinutes,
                DueDate = o.DueDate,
                StartTime = o.StartTime,
                EndTime = o.EndTime,
                Priority = o.Priority,
                Status = o.Status,
                ApprovalStatus = o.ApprovalStatus,
                Description = o.Description,
                References = ParseReferences(o.ReferencesJson),
                OverallProgressPercent = totalPkgs > 0 ? Math.Round((decimal)packedPkgs / totalPkgs * 100m, 2) : 0m,
                TotalPackages = totalPkgs,
                PackedPackages = packedPkgs,
                UnpackedPackages = Math.Max(0, totalPkgs - packedPkgs),
                PassedPackages = passedPkgs,
                FailedPackages = failedPkgs,
                PrintedPackages = printedPkgs,
                CreatedDate = o.CreatedDate,
                CreatedBy = o.CreatedBy,
                PrePackItems = o.PrePackItems.Where(i => !i.IsDeleted).OrderBy(i => i.SortOrder).Select(i =>
                {
                    products.TryGetValue(i.ProductId, out var pr);
                    units.TryGetValue(i.PrePackUnitId, out var preU);
                    units.TryGetValue(i.PackUnitId ?? 0, out var pkU);
                    boms.TryGetValue(i.PackingBomId ?? 0, out var bm);
                    var childPkgs = activePkgs.Where(p => p.PrePackItemId == i.Id).ToList();

                    return new PackingOrderPrePackItemDto
                    {
                        Id = i.Id,
                        PackingOrderId = i.PackingOrderId,
                        SourceProductionOrderId = i.SourceProductionOrderId,
                        SourceProductionOrderNo = i.SourceProductionOrderNo,
                        ProductId = i.ProductId,
                        ProductCode = pr?.ProductCode,
                        ProductName = pr?.ProductName,
                        PrePackUnitId = i.PrePackUnitId,
                        PrePackUnitName = preU?.UnitName,
                        LotNo = i.LotNo,
                        ManufactureDate = i.ManufactureDate,
                        ExpiryDate = i.ExpiryDate,
                        PrePackQty = i.PrePackQty,
                        PackingBomId = i.PackingBomId,
                        PackingBomCode = bm?.BomCode,
                        PackUnitId = i.PackUnitId,
                        PackUnitName = pkU?.UnitName,
                        ConversionRate = i.ConversionRate,
                        MinConversionRate = i.MinConversionRate,
                        MaxConversionRate = i.MaxConversionRate,
                        PlannedPackQty = i.PlannedPackQty,
                        MinPackQty = i.MinPackQty,
                        MaxPackQty = i.MaxPackQty,
                        AllocatedActualPrePackQty = childPkgs.Sum(p => p.ActualPrePackQty),
                        PackedCount = childPkgs.Count(p => p.PackingStatus == 1),
                        SortOrder = i.SortOrder,
                    };
                }).ToList(),
                Materials = o.Materials.Where(m => !m.IsDeleted).OrderBy(m => m.SortOrder).Select(m =>
                {
                    products.TryGetValue(m.MaterialProductId, out var mp);
                    products.TryGetValue(m.SourceProductId ?? 0, out var sp);
                    units.TryGetValue(m.UnitId ?? 0, out var mu);
                    return new PackingOrderMaterialDto
                    {
                        Id = m.Id,
                        PackingOrderId = m.PackingOrderId,
                        PrePackItemId = m.PrePackItemId,
                        SourceProductId = m.SourceProductId,
                        SourceProductCode = sp?.ProductCode,
                        SourceProductName = sp?.ProductName,
                        LotNo = m.LotNo,
                        ManufactureDate = m.ManufactureDate,
                        ExpiryDate = m.ExpiryDate,
                        MaterialProductId = m.MaterialProductId,
                        MaterialCode = mp?.ProductCode,
                        MaterialName = mp?.ProductName,
                        UnitId = m.UnitId,
                        UnitName = mu?.UnitName,
                        BomRatePerPack = m.BomRatePerPack,
                        FixedWastage = m.FixedWastage,
                        WastageRatePercent = m.WastageRatePercent,
                        StandardQty = m.StandardQty,
                        WastageQty = m.WastageQty,
                        RequiredQty = m.RequiredQty,
                        IssuedQty = m.IssuedQty,
                        SortOrder = m.SortOrder,
                        Remark = m.Remark,
                    };
                }).ToList(),
                Packages = pkgDtos,
                ExecutionLogs = logs,
                EmployeeProgress = empProgress,
                VarianceWarnings = warnings,
            };
        }).ToList();
    }
}
