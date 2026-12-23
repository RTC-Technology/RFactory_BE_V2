#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Vật tư đóng gói tổng hợp cho Lệnh đóng gói.
/// </summary>
public partial class PackingOrderMaterial
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong PackingOrderId { get; set; }
    public ulong? PrePackItemId { get; set; }
    public ulong? SourceProductId { get; set; }
    public string LotNo { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }

    public ulong MaterialProductId { get; set; }
    public ulong? UnitId { get; set; }

    public decimal BomRatePerPack { get; set; }
    public decimal FixedWastage { get; set; }
    public decimal WastageRatePercent { get; set; }

    public decimal StandardQty { get; set; }
    public decimal WastageQty { get; set; }
    public decimal RequiredQty { get; set; }
    public decimal IssuedQty { get; set; }

    public int SortOrder { get; set; }
    public string Remark { get; set; }
}
