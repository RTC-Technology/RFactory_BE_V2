using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Disassembly.DTOs;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Infrastructure.Data;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Exceptions;

namespace RFactory.Application.Modules.Disassembly.Services;

public class DisassemblyBomService : IDisassemblyBomService
{
    private readonly RFactoryContext _context;

    public DisassemblyBomService(RFactoryContext context)
    {
        _context = context;
    }

    public async Task<List<DisassemblyBomDto>> GetAllAsync(DisassemblyBomFilterDto? filter = null, CancellationToken ct = default)
    {
        var query = _context.DisassemblyBoms
            .AsNoTracking()
            .Include(b => b.Outputs)
            .Include(b => b.Operations)
            .AsQueryable();

        if (filter?.SourceProductId is > 0)
        {
            query = query.Where(b => b.SourceProductId == filter.SourceProductId.Value);
        }

        if (filter?.IsActive.HasValue == true)
        {
            query = query.Where(b => b.IsActive == filter.IsActive.Value);
        }

        var boms = await query
            .OrderByDescending(b => b.IsDefault)
            .ThenByDescending(b => b.Id)
            .ToListAsync(ct);

        var dtos = await HydrateDtosAsync(boms, ct);

        if (!string.IsNullOrWhiteSpace(filter?.Keyword))
        {
            var kw = filter.Keyword.Trim().ToLowerInvariant();
            dtos = dtos.Where(d =>
                    d.BomCode.ToLowerInvariant().Contains(kw) ||
                    d.BomName.ToLowerInvariant().Contains(kw) ||
                    (d.SourceProductCode?.ToLowerInvariant().Contains(kw) ?? false) ||
                    (d.SourceProductName?.ToLowerInvariant().Contains(kw) ?? false))
                .ToList();
        }

        return dtos;
    }

    public async Task<List<DisassemblyBomDto>> GetByRecoveredProductAsync(ulong recoveredProductId, CancellationToken ct = default)
    {
        var boms = await _context.DisassemblyBoms
            .AsNoTracking()
            .Include(b => b.Outputs)
            .Include(b => b.Operations)
            .Where(b => b.IsActive && b.Outputs.Any(o => !o.IsDeleted && o.RecoveredProductId == recoveredProductId))
            .OrderByDescending(b => b.IsDefault)
            .ThenBy(b => b.BomCode)
            .ToListAsync(ct);

        return await HydrateDtosAsync(boms, ct);
    }

    public async Task<DisassemblyBomDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var bom = await _context.DisassemblyBoms
            .AsNoTracking()
            .Include(b => b.Outputs)
            .Include(b => b.Operations)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (bom is null) return null;
        return (await HydrateDtosAsync(new List<DisassemblyBom> { bom }, ct)).First();
    }

    public async Task<string> GetNextBomCodeAsync(CancellationToken ct = default)
    {
        var existing = await _context.DisassemblyBoms
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(b => b.BomCode)
            .ToListAsync(ct);

        var maxNum = 0;
        var rx = new Regex(@"^BOMTD(\d+)$", RegexOptions.IgnoreCase);
        foreach (var code in existing)
        {
            var m = rx.Match(code ?? string.Empty);
            if (m.Success && int.TryParse(m.Groups[1].Value, out var n) && n > maxNum)
            {
                maxNum = n;
            }
        }

        return $"BOMTD{(maxNum + 1):D5}";
    }

    public async Task<DisassemblyBomDto> CreateAsync(SaveDisassemblyBomRequest request, string currentUser, CancellationToken ct = default)
    {
        await ValidateRequestAsync(request, ct);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var code = string.IsNullOrWhiteSpace(request.BomCode) ? await GetNextBomCodeAsync(ct) : request.BomCode.Trim();

        if (await _context.DisassemblyBoms.IgnoreQueryFilters().AnyAsync(b => b.BomCode == code, ct))
        {
            throw new BusinessException($"Mã định mức tháo dỡ '{code}' đã tồn tại.");
        }

        if (request.IsDefault && request.IsActive)
        {
            await UnsetSiblingDefaultsAsync(request.SourceProductId, request.SourceUnitId, null, actor, now, ct);
        }

        var entity = new DisassemblyBom
        {
            CreatedDate = now,
            CreatedBy = actor,
            BomCode = code,
            BomName = request.BomName.Trim(),
            SourceProductId = request.SourceProductId,
            SourceUnitId = request.SourceUnitId,
            BomType = request.BomType == 2 ? 2 : 1,
            LossRatePercent = request.LossRatePercent,
            Version = request.Version?.Trim(),
            EffectiveDate = request.EffectiveDate?.Date,
            RoutingId = request.RoutingId,
            EstimatedDurationMinutes = Math.Max(0, request.EstimatedDurationMinutes),
            IsDefault = request.IsDefault && request.IsActive,
            IsActive = request.IsActive,
            Remark = request.Remark?.Trim(),
            Outputs = BuildOutputs(request.Outputs, actor, now),
            Operations = BuildOperations(request.Operations, actor, now),
        };

        _context.DisassemblyBoms.Add(entity);
        await _context.SaveChangesAsync(ct);
        return (await GetByIdAsync(entity.Id, ct))!;
    }

    public async Task<DisassemblyBomDto> UpdateAsync(ulong id, SaveDisassemblyBomRequest request, string currentUser, CancellationToken ct = default)
    {
        var entity = await _context.DisassemblyBoms
            .Include(b => b.Outputs)
            .Include(b => b.Operations)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (entity is null)
        {
            throw new NotFoundException(nameof(DisassemblyBom), id);
        }

        await ValidateRequestAsync(request, ct);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var code = string.IsNullOrWhiteSpace(request.BomCode) ? entity.BomCode : request.BomCode.Trim();

        if (!string.Equals(code, entity.BomCode, StringComparison.OrdinalIgnoreCase) &&
            await _context.DisassemblyBoms.IgnoreQueryFilters().AnyAsync(b => b.BomCode == code && b.Id != id, ct))
        {
            throw new BusinessException($"Mã định mức tháo dỡ '{code}' đã tồn tại.");
        }

        if (request.IsDefault && request.IsActive)
        {
            await UnsetSiblingDefaultsAsync(request.SourceProductId, request.SourceUnitId, id, actor, now, ct);
        }

        entity.BomCode = code;
        entity.BomName = request.BomName.Trim();
        entity.SourceProductId = request.SourceProductId;
        entity.SourceUnitId = request.SourceUnitId;
        entity.BomType = request.BomType == 2 ? 2 : 1;
        entity.LossRatePercent = request.LossRatePercent;
        entity.Version = request.Version?.Trim();
        entity.EffectiveDate = request.EffectiveDate?.Date;
        entity.RoutingId = request.RoutingId;
        entity.EstimatedDurationMinutes = Math.Max(0, request.EstimatedDurationMinutes);
        entity.IsDefault = request.IsDefault && request.IsActive;
        entity.IsActive = request.IsActive;
        entity.Remark = request.Remark?.Trim();
        entity.UpdatedDate = now;
        entity.UpdatedBy = actor;

        foreach (var old in entity.Outputs.ToList()) _context.DisassemblyBomOutputs.Remove(old);
        foreach (var old in entity.Operations.ToList()) _context.DisassemblyBomOperations.Remove(old);

        foreach (var o in BuildOutputs(request.Outputs, actor, now))
        {
            o.DisassemblyBomId = id;
            entity.Outputs.Add(o);
        }
        foreach (var op in BuildOperations(request.Operations, actor, now))
        {
            op.DisassemblyBomId = id;
            entity.Operations.Add(op);
        }

        await _context.SaveChangesAsync(ct);
        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<DisassemblyBomDto> CloneAsync(ulong id, string currentUser, CancellationToken ct = default)
    {
        var source = await _context.DisassemblyBoms
            .AsNoTracking()
            .Include(b => b.Outputs)
            .Include(b => b.Operations)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (source is null) throw new NotFoundException(nameof(DisassemblyBom), id);

        var req = new SaveDisassemblyBomRequest
        {
            BomCode = await GetNextBomCodeAsync(ct),
            BomName = $"{source.BomName} (Bản sao)",
            SourceProductId = source.SourceProductId,
            SourceUnitId = source.SourceUnitId,
            BomType = source.BomType,
            LossRatePercent = source.LossRatePercent,
            Version = source.Version,
            EffectiveDate = source.EffectiveDate,
            RoutingId = source.RoutingId,
            EstimatedDurationMinutes = source.EstimatedDurationMinutes,
            IsDefault = false,
            IsActive = true,
            Remark = source.Remark,
            Outputs = source.Outputs.Where(o => !o.IsDeleted).OrderBy(o => o.SortOrder).Select(o => new SaveDisassemblyBomOutputRequest
            {
                RecoveredProductId = o.RecoveredProductId,
                UnitId = o.UnitId,
                OutputNature = o.OutputNature,
                RecoveryRatePercent = o.RecoveryRatePercent,
                FixedQuantity = o.FixedQuantity,
                SortOrder = o.SortOrder,
                Remark = o.Remark,
            }).ToList(),
            Operations = source.Operations.Where(op => !op.IsDeleted).OrderBy(op => op.SequenceNo).Select(op => new SaveDisassemblyBomOperationRequest
            {
                SequenceNo = op.SequenceNo,
                OperationCode = op.OperationCode,
                OperationName = op.OperationName,
                EstimatedMinutes = op.EstimatedMinutes,
                Description = op.Description,
            }).ToList(),
        };

        return await CreateAsync(req, currentUser, ct);
    }

    public async Task<DisassemblyBomDto> ToggleActiveAsync(ulong id, bool isActive, string currentUser, CancellationToken ct = default)
    {
        var entity = await _context.DisassemblyBoms.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (entity is null) throw new NotFoundException(nameof(DisassemblyBom), id);

        entity.IsActive = isActive;
        if (!isActive) entity.IsDefault = false;
        entity.UpdatedDate = DateTime.UtcNow;
        entity.UpdatedBy = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        await _context.SaveChangesAsync(ct);

        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<bool> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _context.DisassemblyBoms
            .Include(b => b.Outputs)
            .Include(b => b.Operations)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (entity is null) return false;

        if (await _context.DisassemblyOrderSourceItems.AnyAsync(i => i.DisassemblyBomId == id, ct))
        {
            throw new BusinessException("Định mức tháo dỡ đã được sử dụng trong Lệnh tháo dỡ, không thể xóa.");
        }

        var now = DateTime.UtcNow;
        entity.IsDeleted = true;
        entity.IsDefault = false;
        entity.UpdatedDate = now;
        foreach (var o in entity.Outputs) { o.IsDeleted = true; o.UpdatedDate = now; }
        foreach (var op in entity.Operations) { op.IsDeleted = true; op.UpdatedDate = now; }

        await _context.SaveChangesAsync(ct);
        return true;
    }

    public async Task<byte[]> ExportExcelAsync(DisassemblyBomFilterDto? filter = null, CancellationToken ct = default)
    {
        var rows = await GetAllAsync(filter, ct);
        using var wb = new XLWorkbook();

        QualityExcelExportHelper.AddTableSheet(
            wb,
            "Định mức tháo dỡ",
            new (string, Func<DisassemblyBomDto, object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Mã BOM", r => r.BomCode, null),
                ("Tên BOM", r => r.BomName, null),
                ("Mã SP nguồn", r => r.SourceProductCode ?? "", null),
                ("Tên SP nguồn", r => r.SourceProductName ?? "", null),
                ("ĐVT nguồn", r => r.SourceUnitName ?? "", null),
                ("Loại định mức", r => r.BomType == 2 ? "Số lượng cố định" : "Tỷ lệ cố định", null),
                ("Tỷ lệ hao hụt (%)", r => r.LossRatePercent, XLAlignmentHorizontalValues.Right),
                ("Mặc định", r => r.IsDefault, XLAlignmentHorizontalValues.Center),
                ("Trạng thái", r => r.IsActive ? "Đang sử dụng" : "Ngừng sử dụng", XLAlignmentHorizontalValues.Center),
            },
            rows);

        var outRows = rows.SelectMany(b => b.Outputs.Select(o => (Bom: b, Out: o))).ToList();
        QualityExcelExportHelper.AddTableSheet(
            wb,
            "Thành phẩm thu hồi",
            new (string, Func<(DisassemblyBomDto Bom, DisassemblyBomOutputDto Out), object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Mã BOM", x => x.Bom.BomCode, null),
                ("Mã TP thu hồi", x => x.Out.RecoveredProductCode ?? "", null),
                ("Tên TP thu hồi", x => x.Out.RecoveredProductName ?? "", null),
                ("Tính chất", x => x.Out.OutputNature == 2 ? "Phụ phẩm" : "Thành phẩm chính", null),
                ("ĐVT", x => x.Out.UnitName ?? "", null),
                ("Tỷ lệ thu hồi (%)", x => x.Out.RecoveryRatePercent, XLAlignmentHorizontalValues.Right),
                ("SL cố định", x => x.Out.FixedQuantity, XLAlignmentHorizontalValues.Right),
            },
            outRows);

        return QualityExcelExportHelper.ToBytes(wb);
    }

    private async Task ValidateRequestAsync(SaveDisassemblyBomRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.BomName))
            throw new BusinessException("Tên định mức tháo dỡ là bắt buộc.");
        if (request.SourceProductId == 0 || request.SourceUnitId == 0)
            throw new BusinessException("Sản phẩm nguồn và ĐVT là bắt buộc.");
        if (!await _context.Products.AnyAsync(p => p.Id == request.SourceProductId, ct))
            throw new BusinessException($"Không tìm thấy sản phẩm nguồn #{request.SourceProductId}.");
        if (request.LossRatePercent < 0 || request.LossRatePercent >= 100)
            throw new BusinessException("Tỷ lệ hao hụt phải trong khoảng [0 .. 100).");
        if (request.Outputs is null || request.Outputs.Count == 0)
            throw new BusinessException("Phải khai báo ít nhất một Thành phẩm thu hồi.");

        foreach (var o in request.Outputs)
        {
            if (o.RecoveredProductId == 0)
                throw new BusinessException("Thành phẩm thu hồi không được để trống.");
            if (request.BomType == 1 && o.RecoveryRatePercent <= 0)
                throw new BusinessException("Tỷ lệ thu hồi (%) phải lớn hơn 0 khi chọn loại Tỷ lệ cố định.");
            if (request.BomType == 2 && o.FixedQuantity <= 0)
                throw new BusinessException("Số lượng cố định phải lớn hơn 0 khi chọn loại Số lượng cố định.");
        }
    }

    private async Task UnsetSiblingDefaultsAsync(ulong sourceProductId, ulong sourceUnitId, ulong? excludeId, string actor, DateTime now, CancellationToken ct)
    {
        var others = await _context.DisassemblyBoms
            .Where(b => b.SourceProductId == sourceProductId
                     && b.SourceUnitId == sourceUnitId
                     && b.IsDefault
                     && (!excludeId.HasValue || b.Id != excludeId.Value))
            .ToListAsync(ct);

        foreach (var b in others)
        {
            b.IsDefault = false;
            b.UpdatedDate = now;
            b.UpdatedBy = actor;
        }
    }

    private static List<DisassemblyBomOutput> BuildOutputs(IEnumerable<SaveDisassemblyBomOutputRequest> items, string actor, DateTime now)
    {
        var i = 1;
        return items.Select(o => new DisassemblyBomOutput
        {
            CreatedDate = now,
            CreatedBy = actor,
            RecoveredProductId = o.RecoveredProductId,
            UnitId = o.UnitId,
            OutputNature = o.OutputNature == 2 ? 2 : 1,
            RecoveryRatePercent = o.RecoveryRatePercent,
            FixedQuantity = o.FixedQuantity,
            SortOrder = o.SortOrder > 0 ? o.SortOrder : i++,
            Remark = o.Remark?.Trim(),
        }).ToList();
    }

    private static List<DisassemblyBomOperation> BuildOperations(IEnumerable<SaveDisassemblyBomOperationRequest> ops, string actor, DateTime now)
    {
        var seq = 0;
        return ops.Where(op => !string.IsNullOrWhiteSpace(op.OperationName)).Select(op =>
        {
            seq++;
            return new DisassemblyBomOperation
            {
                CreatedDate = now,
                CreatedBy = actor,
                SequenceNo = op.SequenceNo > 0 ? op.SequenceNo : seq,
                OperationCode = string.IsNullOrWhiteSpace(op.OperationCode) ? $"CD{seq:D2}" : op.OperationCode.Trim(),
                OperationName = op.OperationName.Trim(),
                EstimatedMinutes = Math.Max(0, op.EstimatedMinutes),
                Description = op.Description?.Trim(),
            };
        }).ToList();
    }

    private async Task<List<DisassemblyBomDto>> HydrateDtosAsync(List<DisassemblyBom> boms, CancellationToken ct)
    {
        if (boms.Count == 0) return new List<DisassemblyBomDto>();

        var prodIds = boms.Select(b => b.SourceProductId)
            .Concat(boms.SelectMany(b => b.Outputs).Select(o => o.RecoveredProductId))
            .Distinct().ToList();

        var unitIds = boms.Select(b => b.SourceUnitId)
            .Concat(boms.SelectMany(b => b.Outputs).Where(o => o.UnitId.HasValue).Select(o => o.UnitId!.Value))
            .Distinct().ToList();

        var products = await _context.Products.AsNoTracking()
            .Where(p => prodIds.Contains(p.Id))
            .Select(p => new { p.Id, p.ProductCode, p.ProductName })
            .ToDictionaryAsync(p => p.Id, ct);

        var units = await _context.Units.AsNoTracking()
            .Where(u => unitIds.Contains(u.Id))
            .Select(u => new { u.Id, u.UnitName })
            .ToDictionaryAsync(u => u.Id, ct);

        return boms.Select(b =>
        {
            products.TryGetValue(b.SourceProductId, out var sp);
            units.TryGetValue(b.SourceUnitId, out var su);

            return new DisassemblyBomDto
            {
                Id = b.Id,
                BomCode = b.BomCode,
                BomName = b.BomName,
                SourceProductId = b.SourceProductId,
                SourceProductCode = sp?.ProductCode,
                SourceProductName = sp?.ProductName,
                SourceUnitId = b.SourceUnitId,
                SourceUnitName = su?.UnitName,
                BomType = b.BomType,
                LossRatePercent = b.LossRatePercent,
                Version = b.Version,
                EffectiveDate = b.EffectiveDate,
                RoutingId = b.RoutingId,
                EstimatedDurationMinutes = b.EstimatedDurationMinutes,
                IsDefault = b.IsDefault,
                IsActive = b.IsActive,
                Remark = b.Remark,
                CreatedDate = b.CreatedDate,
                Outputs = b.Outputs.Where(o => !o.IsDeleted).OrderBy(o => o.SortOrder).Select(o =>
                {
                    products.TryGetValue(o.RecoveredProductId, out var rp);
                    units.TryGetValue(o.UnitId ?? 0, out var ru);
                    return new DisassemblyBomOutputDto
                    {
                        Id = o.Id,
                        DisassemblyBomId = o.DisassemblyBomId,
                        RecoveredProductId = o.RecoveredProductId,
                        RecoveredProductCode = rp?.ProductCode,
                        RecoveredProductName = rp?.ProductName,
                        UnitId = o.UnitId,
                        UnitName = ru?.UnitName,
                        OutputNature = o.OutputNature,
                        RecoveryRatePercent = o.RecoveryRatePercent,
                        FixedQuantity = o.FixedQuantity,
                        SortOrder = o.SortOrder,
                        Remark = o.Remark,
                    };
                }).ToList(),
                Operations = b.Operations.Where(op => !op.IsDeleted).OrderBy(op => op.SequenceNo).Select(op => new DisassemblyBomOperationDto
                {
                    Id = op.Id,
                    SequenceNo = op.SequenceNo,
                    OperationCode = op.OperationCode,
                    OperationName = op.OperationName,
                    EstimatedMinutes = op.EstimatedMinutes,
                    Description = op.Description,
                }).ToList(),
            };
        }).ToList();
    }
}
