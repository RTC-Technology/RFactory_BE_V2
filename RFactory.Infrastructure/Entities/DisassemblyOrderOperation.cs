#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Trạng thái từng công đoạn thực hiện trên Lệnh tháo dỡ.
/// </summary>
public partial class DisassemblyOrderOperation
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong DisassemblyOrderId { get; set; }
    public ulong SourceItemId { get; set; }
    public ulong? RoutingOperationId { get; set; }
    public string OperationCode { get; set; } = string.Empty;
    public string OperationName { get; set; } = string.Empty;
    public int SequenceNo { get; set; }

    /// <summary>1=Chưa thực hiện, 2=Đang thực hiện, 3=Đã hoàn thành</summary>
    public int Status { get; set; } = 1;
}
