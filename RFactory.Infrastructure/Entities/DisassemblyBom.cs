#nullable disable
using System;
using System.Collections.Generic;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Định mức tháo dỡ (BOM ngược: 1 sản phẩm nguồn -> nhiều thành phẩm/bán thành phẩm thu hồi).
/// </summary>
public partial class DisassemblyBom
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public string BomCode { get; set; } = string.Empty;
    public string BomName { get; set; } = string.Empty;

    public ulong SourceProductId { get; set; }
    public ulong SourceUnitId { get; set; }

    /// <summary>1=Tỷ lệ cố định (FixedPercentage), 2=Số lượng cố định (FixedQuantity)</summary>
    public int BomType { get; set; } = 1;

    public decimal LossRatePercent { get; set; }
    public string Version { get; set; }
    public DateTime? EffectiveDate { get; set; }

    public ulong? RoutingId { get; set; }
    public int EstimatedDurationMinutes { get; set; }

    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public string Remark { get; set; }

    public virtual ICollection<DisassemblyBomOutput> Outputs { get; set; } = new List<DisassemblyBomOutput>();
    public virtual ICollection<DisassemblyBomOperation> Operations { get; set; } = new List<DisassemblyBomOperation>();
}
