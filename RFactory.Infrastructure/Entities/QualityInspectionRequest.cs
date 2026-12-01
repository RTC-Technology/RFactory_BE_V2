#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Yêu cầu kiểm tra chất lượng (Quality Inspection Request - YCKT)
/// </summary>
public partial class QualityInspectionRequest
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; }
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public string RequestNo { get; set; }
    public DateTime RequestDate { get; set; }

    /// <summary>
    /// 1=Pending (Chưa thực hiện), 2=InProgress (Đang thực hiện), 3=Completed (Đã hoàn thành), 4=Cancelled (Hủy bỏ)
    /// </summary>
    public int Status { get; set; } = 1;

    /// <summary>
    /// 1=AfterProduction (Kiểm tra TP sau sản xuất), 2=AfterOutsourcing (Kiểm tra TP sau gia công)
    /// </summary>
    public int InspectionPurpose { get; set; } = 1;

    /// <summary>
    /// 1=FinishedGood (Thành phẩm), 2=Operation (Công đoạn)
    /// </summary>
    public int InspectionObject { get; set; } = 1;

    public ulong? ProductionOrderId { get; set; }
    public string ProductionOrderNo { get; set; }
    public ulong? ProductionOrderOperationId { get; set; }
    public string OperationName { get; set; }
    public string StatisticTicketNo { get; set; }

    public string OutsourcingOrderNo { get; set; }
    public string OutsourcingSupplierName { get; set; }

    public ulong? ProductId { get; set; }
    public string ProductCode { get; set; }
    public string ProductName { get; set; }
    public DateTime? ProductionDeadline { get; set; }
    public string LotNo { get; set; }
    public DateTime? ExpiryDate { get; set; }

    public ulong? RequesterId { get; set; }
    public string RequesterName { get; set; }
    public ulong? RequestingDepartmentId { get; set; }
    public string RequestingDepartmentName { get; set; }
    public ulong? AssigneeId { get; set; }
    public string AssigneeName { get; set; }
    public DateTime InspectionDueDate { get; set; }

    /// <summary>
    /// 1=Low (Thấp), 2=Medium (Vừa), 3=High (Cao)
    /// </summary>
    public int Priority { get; set; } = 2;

    public decimal RequestedQuantity { get; set; }
    public ulong? UnitId { get; set; }
    public string UnitName { get; set; }
    public ulong? BaseUnitId { get; set; }
    public string BaseUnitName { get; set; }
    public decimal ConversionRate { get; set; } = 1m;
    public string ConversionFormula { get; set; }
    public decimal ConvertedQuantity { get; set; }

    public bool AllowMultipleExecutions { get; set; }
    public string Description { get; set; }
    public string ReferencesJson { get; set; }
}
