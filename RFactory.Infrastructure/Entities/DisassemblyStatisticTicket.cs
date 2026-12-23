#nullable disable
using System;
using System.Collections.Generic;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Phiếu thống kê tháo dỡ (ghi nhận SL tháo dỡ &amp; thành phẩm thu hồi thực tế).
/// </summary>
public partial class DisassemblyStatisticTicket
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public string TicketNo { get; set; } = string.Empty;
    public DateTime TicketDate { get; set; }

    public ulong DisassemblyOrderId { get; set; }
    public string DisassemblyOrderNo { get; set; } = string.Empty;

    public bool TrackByOperator { get; set; }
    public bool TrackByMachine { get; set; }
    public ulong? ShiftId { get; set; }
    public ulong? RecorderEmployeeId { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int DowntimeMinutes { get; set; }
    public int ActualDurationMinutes { get; set; }
    public string DowntimeLogsJson { get; set; }
    public string Remark { get; set; }

    public virtual ICollection<DisassemblyStatisticLine> Lines { get; set; } = new List<DisassemblyStatisticLine>();
}
