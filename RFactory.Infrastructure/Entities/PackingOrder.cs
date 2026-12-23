#nullable disable
using System;
using System.Collections.Generic;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Lệnh đóng gói sau sản xuất (AMIS Packing Order).
/// </summary>
public partial class PackingOrder
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public string OrderNo { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }

    /// <summary>PRODUCTION_ORDER | MANUAL</summary>
    public string SourceType { get; set; } = "PRODUCTION_ORDER";
    public ulong? ProductionOrderId { get; set; }
    public string ProductionOrderNo { get; set; }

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

    public virtual ICollection<PackingOrderPrePackItem> PrePackItems { get; set; } = new List<PackingOrderPrePackItem>();
    public virtual ICollection<PackingOrderMaterial> Materials { get; set; } = new List<PackingOrderMaterial>();
    public virtual ICollection<PackingOrderPackage> Packages { get; set; } = new List<PackingOrderPackage>();
    public virtual ICollection<PackingExecutionLog> ExecutionLogs { get; set; } = new List<PackingExecutionLog>();
}
