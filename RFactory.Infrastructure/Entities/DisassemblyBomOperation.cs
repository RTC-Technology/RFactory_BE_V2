#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Công đoạn thuộc Quy trình tháo dỡ (gắn trực tiếp trên BOM tháo dỡ khi không dùng Routing chung).
/// </summary>
public partial class DisassemblyBomOperation
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong DisassemblyBomId { get; set; }
    public int SequenceNo { get; set; } = 1;
    public string OperationCode { get; set; } = string.Empty;
    public string OperationName { get; set; } = string.Empty;
    public int EstimatedMinutes { get; set; }
    public string Description { get; set; }
}
