#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Thành phẩm / bán thành phẩm thu hồi dự kiến &amp; thực tế thuộc Lệnh tháo dỡ.
/// </summary>
public partial class DisassemblyOrderRecoveredItem
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong DisassemblyOrderId { get; set; }
    public ulong SourceItemId { get; set; }
    public ulong RecoveredProductId { get; set; }
    public ulong? UnitId { get; set; }

    public int OutputNature { get; set; } = 1;
    public decimal RecoveryRateOrQty { get; set; }
    public decimal PlannedQty { get; set; }
    public decimal ActualRecoveredQty { get; set; }
    public decimal QcPassedQty { get; set; }
    public decimal ReceivedWarehouseQty { get; set; }

    public int SortOrder { get; set; }
}
