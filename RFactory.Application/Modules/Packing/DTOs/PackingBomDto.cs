using System;
using System.Collections.Generic;

namespace RFactory.Application.Modules.Packing.DTOs;

public class PackingBomFilterDto
{
    public string? Keyword { get; set; }
    public ulong? ProductId { get; set; }
    public bool? IsActive { get; set; }
}

public class PackingBomDto
{
    public ulong Id { get; set; }
    public string BomCode { get; set; } = string.Empty;
    public string BomName { get; set; } = string.Empty;

    public ulong ProductId { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public string? ProductVariant { get; set; }

    public ulong PrePackUnitId { get; set; }
    public string? PrePackUnitName { get; set; }
    public ulong PackUnitId { get; set; }
    public string? PackUnitName { get; set; }

    public decimal ConversionRate { get; set; }
    public decimal? MinConversionRate { get; set; }
    public decimal? MaxConversionRate { get; set; }

    public string? Version { get; set; }
    public DateTime? EffectiveDate { get; set; }

    public decimal LengthCm { get; set; }
    public decimal WidthCm { get; set; }
    public decimal HeightCm { get; set; }
    public decimal VolumeM3 { get; set; }
    public decimal WeightKg { get; set; }

    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public string? Remark { get; set; }

    public DateTime CreatedDate { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public string? UpdatedBy { get; set; }

    public List<PackingBomMaterialDto> Materials { get; set; } = new();
}

public class PackingBomMaterialDto
{
    public ulong Id { get; set; }
    public ulong PackingBomId { get; set; }
    public ulong MaterialProductId { get; set; }
    public string? MaterialCode { get; set; }
    public string? MaterialName { get; set; }
    public ulong? UnitId { get; set; }
    public string? UnitName { get; set; }

    public decimal QuantityPerPack { get; set; }
    public decimal FixedWastage { get; set; }
    public decimal WastageRatePercent { get; set; }
    public int SortOrder { get; set; }
    public string? Remark { get; set; }
}

public class SavePackingBomRequest
{
    public string? BomCode { get; set; }
    public string BomName { get; set; } = string.Empty;

    public ulong ProductId { get; set; }
    public string? ProductVariant { get; set; }

    public ulong PrePackUnitId { get; set; }
    public ulong PackUnitId { get; set; }

    public decimal ConversionRate { get; set; }
    public decimal? MinConversionRate { get; set; }
    public decimal? MaxConversionRate { get; set; }

    public string? Version { get; set; }
    public DateTime? EffectiveDate { get; set; }

    public decimal LengthCm { get; set; }
    public decimal WidthCm { get; set; }
    public decimal HeightCm { get; set; }
    public decimal VolumeM3 { get; set; }
    public decimal WeightKg { get; set; }

    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Remark { get; set; }

    public List<SavePackingBomMaterialRequest> Materials { get; set; } = new();
}

public class SavePackingBomMaterialRequest
{
    public ulong MaterialProductId { get; set; }
    public ulong? UnitId { get; set; }
    public decimal QuantityPerPack { get; set; }
    public decimal FixedWastage { get; set; }
    public decimal WastageRatePercent { get; set; }
    public int SortOrder { get; set; }
    public string? Remark { get; set; }
}

public class TogglePackingBomActiveRequest
{
    public bool IsActive { get; set; }
}
