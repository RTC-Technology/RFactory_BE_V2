using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Application.Modules.Packing.DTOs;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Infrastructure.Data;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Exceptions;

namespace RFactory.Application.Modules.Packing.Services;

public class PackingBomService : IPackingBomService
{
    private readonly RFactoryContext _context;

    public PackingBomService(RFactoryContext context)
    {
        _context = context;
    }

    public async Task<List<PackingBomDto>> GetAllAsync(PackingBomFilterDto? filter = null, CancellationToken ct = default)
    {
        var query = _context.PackingBoms
            .AsNoTracking()
            .Include(b => b.Materials)
            .AsQueryable();

        if (filter?.ProductId is > 0)
        {
            query = query.Where(b => b.ProductId == filter.ProductId.Value);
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
                    (d.ProductCode?.ToLowerInvariant().Contains(kw) ?? false) ||
                    (d.ProductName?.ToLowerInvariant().Contains(kw) ?? false))
                .ToList();
        }

        return dtos;
    }

    public async Task<PackingBomDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var bom = await _context.PackingBoms
            .AsNoTracking()
            .Include(b => b.Materials)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (bom is null) return null;
        return (await HydrateDtosAsync(new List<PackingBom> { bom }, ct)).First();
    }

    public async Task<PackingBomDto?> GetDefaultForProductAsync(ulong productId, ulong? prePackUnitId = null, CancellationToken ct = default)
    {
        var query = _context.PackingBoms
            .AsNoTracking()
            .Include(b => b.Materials)
            .Where(b => b.ProductId == productId && b.IsActive);

        if (prePackUnitId is > 0)
        {
            query = query.Where(b => b.PrePackUnitId == prePackUnitId.Value);
        }

        var bom = await query
            .OrderByDescending(b => b.IsDefault)
            .ThenByDescending(b => b.Id)
            .FirstOrDefaultAsync(ct);

        if (bom is null) return null;
        return (await HydrateDtosAsync(new List<PackingBom> { bom }, ct)).First();
    }

    public async Task<string> GetNextBomCodeAsync(CancellationToken ct = default)
    {
        var existing = await _context.PackingBoms
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(b => b.BomCode)
            .ToListAsync(ct);

        var maxNum = 0;
        var rx = new Regex(@"^BOMDG(\d+)$", RegexOptions.IgnoreCase);
        foreach (var code in existing)
        {
            var m = rx.Match(code ?? string.Empty);
            if (m.Success && int.TryParse(m.Groups[1].Value, out var n) && n > maxNum)
            {
                maxNum = n;
            }
        }

        return $"BOMDG{(maxNum + 1):D5}";
    }

    public async Task<PackingBomDto> CreateAsync(SavePackingBomRequest request, string currentUser, CancellationToken ct = default)
    {
        await ValidateRequestAsync(request, currentId: null, ct);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var bomCode = string.IsNullOrWhiteSpace(request.BomCode)
            ? await GetNextBomCodeAsync(ct)
            : request.BomCode.Trim();

        if (await _context.PackingBoms.IgnoreQueryFilters().AnyAsync(b => b.BomCode == bomCode, ct))
        {
            throw new BusinessException($"Mã định mức đóng gói '{bomCode}' đã tồn tại.");
        }

        if (request.IsDefault && request.IsActive)
        {
            await UnsetSiblingDefaultsAsync(request.ProductId, request.PrePackUnitId, request.PackUnitId, null, actor, now, ct);
        }

        var entity = new PackingBom
        {
            CreatedDate = now,
            CreatedBy = actor,
            BomCode = bomCode,
            BomName = request.BomName.Trim(),
            ProductId = request.ProductId,
            ProductVariant = request.ProductVariant?.Trim(),
            PrePackUnitId = request.PrePackUnitId,
            PackUnitId = request.PackUnitId,
            ConversionRate = request.ConversionRate,
            MinConversionRate = request.MinConversionRate,
            MaxConversionRate = request.MaxConversionRate,
            Version = request.Version?.Trim(),
            EffectiveDate = request.EffectiveDate?.Date,
            LengthCm = request.LengthCm,
            WidthCm = request.WidthCm,
            HeightCm = request.HeightCm,
            VolumeM3 = request.VolumeM3 > 0 ? request.VolumeM3 : ComputeVolumeM3(request.LengthCm, request.WidthCm, request.HeightCm),
            WeightKg = request.WeightKg,
            IsDefault = request.IsDefault && request.IsActive,
            IsActive = request.IsActive,
            Remark = request.Remark?.Trim(),
            Materials = BuildMaterials(request.Materials, actor, now),
        };

        _context.PackingBoms.Add(entity);
        await _context.SaveChangesAsync(ct);

        return (await GetByIdAsync(entity.Id, ct))!;
    }

    public async Task<PackingBomDto> UpdateAsync(ulong id, SavePackingBomRequest request, string currentUser, CancellationToken ct = default)
    {
        var entity = await _context.PackingBoms
            .Include(b => b.Materials)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (entity is null)
        {
            throw new NotFoundException(nameof(PackingBom), id);
        }

        await ValidateRequestAsync(request, currentId: id, ct);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var bomCode = string.IsNullOrWhiteSpace(request.BomCode) ? entity.BomCode : request.BomCode.Trim();

        if (!string.Equals(bomCode, entity.BomCode, StringComparison.OrdinalIgnoreCase) &&
            await _context.PackingBoms.IgnoreQueryFilters().AnyAsync(b => b.BomCode == bomCode && b.Id != id, ct))
        {
            throw new BusinessException($"Mã định mức đóng gói '{bomCode}' đã tồn tại.");
        }

        if (request.IsDefault && request.IsActive)
        {
            await UnsetSiblingDefaultsAsync(request.ProductId, request.PrePackUnitId, request.PackUnitId, id, actor, now, ct);
        }

        entity.BomCode = bomCode;
        entity.BomName = request.BomName.Trim();
        entity.ProductId = request.ProductId;
        entity.ProductVariant = request.ProductVariant?.Trim();
        entity.PrePackUnitId = request.PrePackUnitId;
        entity.PackUnitId = request.PackUnitId;
        entity.ConversionRate = request.ConversionRate;
        entity.MinConversionRate = request.MinConversionRate;
        entity.MaxConversionRate = request.MaxConversionRate;
        entity.Version = request.Version?.Trim();
        entity.EffectiveDate = request.EffectiveDate?.Date;
        entity.LengthCm = request.LengthCm;
        entity.WidthCm = request.WidthCm;
        entity.HeightCm = request.HeightCm;
        entity.VolumeM3 = request.VolumeM3 > 0 ? request.VolumeM3 : ComputeVolumeM3(request.LengthCm, request.WidthCm, request.HeightCm);
        entity.WeightKg = request.WeightKg;
        entity.IsDefault = request.IsDefault && request.IsActive;
        entity.IsActive = request.IsActive;
        entity.Remark = request.Remark?.Trim();
        entity.UpdatedDate = now;
        entity.UpdatedBy = actor;

        foreach (var existing in entity.Materials.ToList())
        {
            _context.PackingBomMaterials.Remove(existing);
        }

        foreach (var mat in BuildMaterials(request.Materials, actor, now))
        {
            mat.PackingBomId = id;
            entity.Materials.Add(mat);
        }

        await _context.SaveChangesAsync(ct);
        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<PackingBomDto> CloneAsync(ulong id, string currentUser, CancellationToken ct = default)
    {
        var source = await _context.PackingBoms
            .AsNoTracking()
            .Include(b => b.Materials)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (source is null)
        {
            throw new NotFoundException(nameof(PackingBom), id);
        }

        var nextCode = await GetNextBomCodeAsync(ct);
        var cloneReq = new SavePackingBomRequest
        {
            BomCode = nextCode,
            BomName = $"{source.BomName} (Bản sao)",
            ProductId = source.ProductId,
            ProductVariant = source.ProductVariant,
            PrePackUnitId = source.PrePackUnitId,
            PackUnitId = source.PackUnitId,
            ConversionRate = source.ConversionRate,
            MinConversionRate = source.MinConversionRate,
            MaxConversionRate = source.MaxConversionRate,
            Version = source.Version,
            EffectiveDate = source.EffectiveDate,
            LengthCm = source.LengthCm,
            WidthCm = source.WidthCm,
            HeightCm = source.HeightCm,
            VolumeM3 = source.VolumeM3,
            WeightKg = source.WeightKg,
            IsDefault = false,
            IsActive = true,
            Remark = source.Remark,
            Materials = source.Materials.OrderBy(m => m.SortOrder).Select(m => new SavePackingBomMaterialRequest
            {
                MaterialProductId = m.MaterialProductId,
                UnitId = m.UnitId,
                QuantityPerPack = m.QuantityPerPack,
                FixedWastage = m.FixedWastage,
                WastageRatePercent = m.WastageRatePercent,
                SortOrder = m.SortOrder,
                Remark = m.Remark,
            }).ToList(),
        };

        return await CreateAsync(cloneReq, currentUser, ct);
    }

    public async Task<PackingBomDto> ToggleActiveAsync(ulong id, bool isActive, string currentUser, CancellationToken ct = default)
    {
        var entity = await _context.PackingBoms.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (entity is null)
        {
            throw new NotFoundException(nameof(PackingBom), id);
        }

        entity.IsActive = isActive;
        if (!isActive)
        {
            entity.IsDefault = false;
        }
        entity.UpdatedDate = DateTime.UtcNow;
        entity.UpdatedBy = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        await _context.SaveChangesAsync(ct);

        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<bool> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _context.PackingBoms
            .Include(b => b.Materials)
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (entity is null) return false;

        var inUse = await _context.PackingOrderPrePackItems.AnyAsync(i => i.PackingBomId == id, ct);
        if (inUse)
        {
            throw new BusinessException("Định mức đóng gói đã được sử dụng trong Lệnh đóng gói, không thể xóa.");
        }

        var now = DateTime.UtcNow;
        entity.IsDeleted = true;
        entity.IsDefault = false;
        entity.UpdatedDate = now;
        foreach (var mat in entity.Materials)
        {
            mat.IsDeleted = true;
            mat.UpdatedDate = now;
        }

        await _context.SaveChangesAsync(ct);
        return true;
    }

    public async Task<byte[]> ExportExcelAsync(PackingBomFilterDto? filter = null, CancellationToken ct = default)
    {
        var rows = await GetAllAsync(filter, ct);

        using var wb = new XLWorkbook();
        QualityExcelExportHelper.AddTableSheet(
            wb,
            "Định mức đóng gói",
            new (string, Func<PackingBomDto, object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Mã BOM", r => r.BomCode, null),
                ("Tên BOM", r => r.BomName, null),
                ("Mã SP trước đóng gói", r => r.ProductCode ?? "", null),
                ("Tên SP trước đóng gói", r => r.ProductName ?? "", null),
                ("ĐVT trước đóng gói", r => r.PrePackUnitName ?? "", null),
                ("ĐVT đóng gói", r => r.PackUnitName ?? "", null),
                ("Tỷ lệ chuyển đổi", r => r.ConversionRate, XLAlignmentHorizontalValues.Right),
                ("Tỷ lệ tối thiểu", r => r.MinConversionRate, XLAlignmentHorizontalValues.Right),
                ("Tỷ lệ tối đa", r => r.MaxConversionRate, XLAlignmentHorizontalValues.Right),
                ("Phiên bản", r => r.Version ?? "", null),
                ("Hiệu lực", r => r.EffectiveDate, XLAlignmentHorizontalValues.Center),
                ("BOM mặc định", r => r.IsDefault, XLAlignmentHorizontalValues.Center),
                ("Trạng thái", r => r.IsActive ? "Đang sử dụng" : "Ngừng sử dụng", XLAlignmentHorizontalValues.Center),
                ("Diễn giải", r => r.Remark ?? "", null),
            },
            rows);

        var matRows = rows.SelectMany(b => b.Materials.Select(m => (Bom: b, Mat: m))).ToList();
        QualityExcelExportHelper.AddTableSheet(
            wb,
            "Vật tư đóng gói",
            new (string, Func<(PackingBomDto Bom, PackingBomMaterialDto Mat), object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Mã BOM", x => x.Bom.BomCode, null),
                ("Mã vật tư", x => x.Mat.MaterialCode ?? "", null),
                ("Tên vật tư", x => x.Mat.MaterialName ?? "", null),
                ("ĐVT", x => x.Mat.UnitName ?? "", null),
                ("Định mức / 1 ĐVT ĐG", x => x.Mat.QuantityPerPack, XLAlignmentHorizontalValues.Right),
                ("Hao hụt cố định", x => x.Mat.FixedWastage, XLAlignmentHorizontalValues.Right),
                ("Tỷ lệ hao hụt (%)", x => x.Mat.WastageRatePercent, XLAlignmentHorizontalValues.Right),
                ("Ghi chú", x => x.Mat.Remark ?? "", null),
            },
            matRows);

        return QualityExcelExportHelper.ToBytes(wb);
    }

    private async Task ValidateRequestAsync(SavePackingBomRequest request, ulong? currentId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.BomName))
        {
            throw new BusinessException("Tên định mức đóng gói là bắt buộc.");
        }

        if (request.ProductId == 0)
        {
            throw new BusinessException("Sản phẩm trước đóng gói là bắt buộc.");
        }

        if (!await _context.Products.AnyAsync(p => p.Id == request.ProductId, ct))
        {
            throw new BusinessException($"Không tìm thấy sản phẩm #{request.ProductId}.");
        }

        if (request.PrePackUnitId == 0 || request.PackUnitId == 0)
        {
            throw new BusinessException("ĐVT trước đóng gói và ĐVT đóng gói là bắt buộc.");
        }

        if (request.ConversionRate <= 0)
        {
            throw new BusinessException("Tỷ lệ chuyển đổi phải lớn hơn 0.");
        }

        var settings = await SystemSettingService.ReadPackingSettingsAsync(_context, ct);
        if (settings.EnableMinMaxConversion)
        {
            var min = request.MinConversionRate ?? request.ConversionRate;
            var max = request.MaxConversionRate ?? request.ConversionRate;
            if (min <= 0 || max <= 0 || min > request.ConversionRate || request.ConversionRate > max)
            {
                throw new BusinessException("Tỷ lệ chuyển đổi phải thỏa: 0 < Tối thiểu <= Chuẩn <= Tối đa.");
            }
        }
        else
        {
            if (request.MinConversionRate.HasValue && (request.MinConversionRate <= 0 || request.MinConversionRate > request.ConversionRate))
            {
                throw new BusinessException("Tỷ lệ chuyển đổi tối thiểu phải > 0 và <= tỷ lệ chuẩn.");
            }
            if (request.MaxConversionRate.HasValue && (request.MaxConversionRate <= 0 || request.MaxConversionRate < request.ConversionRate))
            {
                throw new BusinessException("Tỷ lệ chuyển đổi tối đa phải > 0 và >= tỷ lệ chuẩn.");
            }
        }

        foreach (var mat in request.Materials)
        {
            if (mat.MaterialProductId == 0)
            {
                throw new BusinessException("Vật tư đóng gói không được để trống.");
            }
            if (mat.QuantityPerPack < 0 || mat.FixedWastage < 0 || mat.WastageRatePercent < 0)
            {
                throw new BusinessException("Định mức và tỷ lệ hao hụt vật tư phải >= 0.");
            }
        }
    }

    private async Task UnsetSiblingDefaultsAsync(
        ulong productId,
        ulong prePackUnitId,
        ulong packUnitId,
        ulong? excludeId,
        string actor,
        DateTime now,
        CancellationToken ct)
    {
        var siblings = await _context.PackingBoms
            .Where(b => b.ProductId == productId
                     && b.PrePackUnitId == prePackUnitId
                     && b.PackUnitId == packUnitId
                     && b.IsDefault
                     && (!excludeId.HasValue || b.Id != excludeId.Value))
            .ToListAsync(ct);

        foreach (var s in siblings)
        {
            s.IsDefault = false;
            s.UpdatedDate = now;
            s.UpdatedBy = actor;
        }
    }

    private static List<PackingBomMaterial> BuildMaterials(
        IEnumerable<SavePackingBomMaterialRequest> items,
        string actor,
        DateTime now)
    {
        var index = 1;
        return items.Select(m => new PackingBomMaterial
        {
            CreatedDate = now,
            CreatedBy = actor,
            MaterialProductId = m.MaterialProductId,
            UnitId = m.UnitId,
            QuantityPerPack = m.QuantityPerPack,
            FixedWastage = m.FixedWastage,
            WastageRatePercent = m.WastageRatePercent,
            SortOrder = m.SortOrder > 0 ? m.SortOrder : index++,
            Remark = m.Remark?.Trim(),
        }).ToList();
    }

    private static decimal ComputeVolumeM3(decimal lCm, decimal wCm, decimal hCm)
        => lCm > 0 && wCm > 0 && hCm > 0 ? Math.Round((lCm * wCm * hCm) / 1_000_000m, 6) : 0m;

    private async Task<List<PackingBomDto>> HydrateDtosAsync(List<PackingBom> boms, CancellationToken ct)
    {
        if (boms.Count == 0) return new List<PackingBomDto>();

        var productIds = boms.Select(b => b.ProductId)
            .Concat(boms.SelectMany(b => b.Materials).Select(m => m.MaterialProductId))
            .Distinct()
            .ToList();

        var unitIds = boms.SelectMany(b => new[] { b.PrePackUnitId, b.PackUnitId })
            .Concat(boms.SelectMany(b => b.Materials).Where(m => m.UnitId.HasValue).Select(m => m.UnitId!.Value))
            .Distinct()
            .ToList();

        var products = await _context.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.ProductCode, p.ProductName })
            .ToDictionaryAsync(p => p.Id, ct);

        var units = await _context.Units
            .AsNoTracking()
            .Where(u => unitIds.Contains(u.Id))
            .Select(u => new { u.Id, u.UnitName })
            .ToDictionaryAsync(u => u.Id, ct);

        return boms.Select(b =>
        {
            products.TryGetValue(b.ProductId, out var prod);
            units.TryGetValue(b.PrePackUnitId, out var preUnit);
            units.TryGetValue(b.PackUnitId, out var packUnit);

            return new PackingBomDto
            {
                Id = b.Id,
                BomCode = b.BomCode,
                BomName = b.BomName,
                ProductId = b.ProductId,
                ProductCode = prod?.ProductCode,
                ProductName = prod?.ProductName,
                ProductVariant = b.ProductVariant,
                PrePackUnitId = b.PrePackUnitId,
                PrePackUnitName = preUnit?.UnitName,
                PackUnitId = b.PackUnitId,
                PackUnitName = packUnit?.UnitName,
                ConversionRate = b.ConversionRate,
                MinConversionRate = b.MinConversionRate,
                MaxConversionRate = b.MaxConversionRate,
                Version = b.Version,
                EffectiveDate = b.EffectiveDate,
                LengthCm = b.LengthCm,
                WidthCm = b.WidthCm,
                HeightCm = b.HeightCm,
                VolumeM3 = b.VolumeM3,
                WeightKg = b.WeightKg,
                IsDefault = b.IsDefault,
                IsActive = b.IsActive,
                Remark = b.Remark,
                CreatedDate = b.CreatedDate,
                CreatedBy = b.CreatedBy,
                UpdatedDate = b.UpdatedDate,
                UpdatedBy = b.UpdatedBy,
                Materials = b.Materials
                    .Where(m => !m.IsDeleted)
                    .OrderBy(m => m.SortOrder)
                    .ThenBy(m => m.Id)
                    .Select(m =>
                    {
                        products.TryGetValue(m.MaterialProductId, out var matProd);
                        units.TryGetValue(m.UnitId ?? 0, out var matUnit);
                        return new PackingBomMaterialDto
                        {
                            Id = m.Id,
                            PackingBomId = m.PackingBomId,
                            MaterialProductId = m.MaterialProductId,
                            MaterialCode = matProd?.ProductCode,
                            MaterialName = matProd?.ProductName,
                            UnitId = m.UnitId,
                            UnitName = matUnit?.UnitName,
                            QuantityPerPack = m.QuantityPerPack,
                            FixedWastage = m.FixedWastage,
                            WastageRatePercent = m.WastageRatePercent,
                            SortOrder = m.SortOrder,
                            Remark = m.Remark,
                        };
                    })
                    .ToList(),
            };
        }).ToList();
    }
}
