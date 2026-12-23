#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Thành phẩm / bán thành phẩm / phụ phẩm thu hồi từ Định mức tháo dỡ.
/// </summary>
public partial class DisassemblyBomOutput
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong DisassemblyBomId { get; set; }
    public ulong RecoveredProductId { get; set; }
    public ulong? UnitId { get; set; }

    /// <summary>1=Thành phẩm chính (MainProduct), 2=Phụ phẩm / Phế liệu thu hồi (ByProduct)</summary>
    public int OutputNature { get; set; } = 1;

    public decimal RecoveryRatePercent { get; set; }
    public decimal FixedQuantity { get; set; }

    public int SortOrder { get; set; }
    public string Remark { get; set; }
}
