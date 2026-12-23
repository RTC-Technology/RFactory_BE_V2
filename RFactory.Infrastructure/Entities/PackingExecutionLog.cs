#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Lịch sử ghi nhận kết quả đóng gói theo nhân viên.
/// </summary>
public partial class PackingExecutionLog
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong PackingOrderId { get; set; }
    public ulong PrePackItemId { get; set; }
    public ulong PackageId { get; set; }
    public ulong EmployeeId { get; set; }

    public DateTime RecordedAt { get; set; }
    public int DurationSeconds { get; set; }
    public decimal ActualPrePackQty { get; set; }

    /// <summary>1=Đạt, 2=Lỗi</summary>
    public int QcResult { get; set; } = 1;

    public string ScanPayload { get; set; }
    public string Remark { get; set; }
}
