#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Vật tư tiêu hao trên Định mức đóng gói (thùng, nhãn, băng keo, túi...)
/// </summary>
public partial class PackingBomMaterial
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong PackingBomId { get; set; }
    public ulong MaterialProductId { get; set; }
    public ulong? UnitId { get; set; }

    public decimal QuantityPerPack { get; set; }
    public decimal FixedWastage { get; set; }
    public decimal WastageRatePercent { get; set; }

    public int SortOrder { get; set; }
    public string Remark { get; set; }
}
