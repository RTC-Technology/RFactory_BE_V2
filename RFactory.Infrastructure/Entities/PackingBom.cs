#nullable disable
using System;
using System.Collections.Generic;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Định mức đóng gói (Packing BOM) — độc lập với BOM sản xuất.
/// </summary>
public partial class PackingBom
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public string BomCode { get; set; } = string.Empty;
    public string BomName { get; set; } = string.Empty;

    public ulong ProductId { get; set; }
    public string ProductVariant { get; set; }

    public ulong PrePackUnitId { get; set; }
    public ulong PackUnitId { get; set; }

    public decimal ConversionRate { get; set; }
    public decimal? MinConversionRate { get; set; }
    public decimal? MaxConversionRate { get; set; }

    public string Version { get; set; }
    public DateTime? EffectiveDate { get; set; }

    public decimal LengthCm { get; set; }
    public decimal WidthCm { get; set; }
    public decimal HeightCm { get; set; }
    public decimal VolumeM3 { get; set; }
    public decimal WeightKg { get; set; }

    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public string Remark { get; set; }

    public virtual ICollection<PackingBomMaterial> Materials { get; set; } = new List<PackingBomMaterial>();
}
