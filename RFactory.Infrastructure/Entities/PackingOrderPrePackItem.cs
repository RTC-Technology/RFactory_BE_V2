#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Sản phẩm trước đóng gói thuộc Lệnh đóng gói.
/// </summary>
public partial class PackingOrderPrePackItem
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong PackingOrderId { get; set; }
    public ulong? SourceProductionOrderId { get; set; }
    public string SourceProductionOrderNo { get; set; }

    public ulong ProductId { get; set; }
    public ulong PrePackUnitId { get; set; }
    public string LotNo { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }

    public decimal PrePackQty { get; set; }

    public ulong? PackingBomId { get; set; }
    public ulong? PackUnitId { get; set; }

    public decimal ConversionRate { get; set; } = 1m;
    public decimal? MinConversionRate { get; set; }
    public decimal? MaxConversionRate { get; set; }

    public decimal PlannedPackQty { get; set; }
    public decimal? MinPackQty { get; set; }
    public decimal? MaxPackQty { get; set; }

    public int SortOrder { get; set; }
}
