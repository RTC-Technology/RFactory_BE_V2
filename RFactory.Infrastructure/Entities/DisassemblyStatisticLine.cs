#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Chi tiết dòng thống kê tháo dỡ (SP tháo dỡ &amp; Thành phẩm thu hồi, kèm máy/nhân viên).
/// </summary>
public partial class DisassemblyStatisticLine
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong TicketId { get; set; }

    /// <summary>1=DisassembledSource (SP tháo dỡ), 2=RecoveredOutput (TP thu hồi)</summary>
    public int LineType { get; set; }

    public ulong? SourceItemId { get; set; }
    public ulong? RecoveredItemId { get; set; }
    public ulong ProductId { get; set; }
    public ulong? UnitId { get; set; }

    public decimal Quantity { get; set; }
    public decimal PassedQty { get; set; }

    public ulong? MachineId { get; set; }
    public ulong? EmployeeId { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int DowntimeMinutes { get; set; }
    public string Remark { get; set; }
}
