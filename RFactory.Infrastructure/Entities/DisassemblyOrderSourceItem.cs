#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Sản phẩm nguồn đưa vào tháo dỡ thuộc Lệnh tháo dỡ.
/// </summary>
public partial class DisassemblyOrderSourceItem
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong DisassemblyOrderId { get; set; }
    public string SourceDocType { get; set; }
    public ulong? SourceDocId { get; set; }
    public string SourceDocNo { get; set; }

    public ulong SourceProductId { get; set; }
    public ulong UnitId { get; set; }
    public ulong? BaseUnitId { get; set; }
    public decimal ConversionRate { get; set; } = 1m;
    public string ConversionFormula { get; set; } = "*";

    public decimal SourceQty { get; set; }
    public decimal BaseSourceQty { get; set; }

    public ulong? DisassemblyBomId { get; set; }
    public int BomType { get; set; } = 1;
    public ulong? RoutingId { get; set; }

    /// <summary>0=Chưa nhận, 1=Đang nhận, 2=Đã nhận đủ</summary>
    public int IssueStatus { get; set; }
    public decimal IssuedQty { get; set; }
    public decimal DisassembledQty { get; set; }
    public decimal PassedDisassembledQty { get; set; }

    public int SortOrder { get; set; }
}
