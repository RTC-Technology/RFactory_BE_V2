#nullable disable
using System;
using System.Collections.Generic;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Lệnh tháo dỡ (AMIS Disassembly Order).
/// </summary>
public partial class DisassemblyOrder
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public string OrderNo { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }

    /// <summary>SALES_ORDER | MASTER_PLAN | PRODUCTION_ORDER | MANUAL</summary>
    public string SourceType { get; set; } = "MANUAL";
    public ulong? FactoryId { get; set; }
    public ulong? AssigneeEmployeeId { get; set; }

    public int DurationMinutes { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }

    /// <summary>1=Thấp, 2=Vừa, 3=Cao</summary>
    public int Priority { get; set; } = 2;

    /// <summary>1=Chưa thực hiện, 2=Đang thực hiện, 3=Đã hoàn thành, 4=Tạm dừng, 5=Hủy bỏ</summary>
    public int Status { get; set; } = 1;

    /// <summary>1=Chờ duyệt, 2=Đã duyệt, 3=Từ chối</summary>
    public int ApprovalStatus { get; set; } = 1;

    public string Description { get; set; }
    public string ReferencesJson { get; set; }

    public virtual ICollection<DisassemblyOrderSourceItem> SourceItems { get; set; } = new List<DisassemblyOrderSourceItem>();
    public virtual ICollection<DisassemblyOrderRecoveredItem> RecoveredItems { get; set; } = new List<DisassemblyOrderRecoveredItem>();
    public virtual ICollection<DisassemblyOrderOperation> Operations { get; set; } = new List<DisassemblyOrderOperation>();
    public virtual ICollection<DisassemblyStatisticTicket> StatisticTickets { get; set; } = new List<DisassemblyStatisticTicket>();
}
