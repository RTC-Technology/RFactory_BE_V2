using System;
using System.Collections.Generic;

namespace RFactory.Application.Modules.Quality.DTOs;

public class QualityInspectionRequestDto
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? UpdatedDate { get; set; }
    public string? UpdatedBy { get; set; }

    public string RequestNo { get; set; } = string.Empty;
    public DateTime RequestDate { get; set; }

    /// <summary>
    /// 1=Pending (Chưa thực hiện), 2=InProgress (Đang thực hiện), 3=Completed (Đã hoàn thành), 4=Cancelled (Hủy bỏ)
    /// </summary>
    public int Status { get; set; } = 1;
    public string StatusName => Status switch
    {
        1 => "Chưa thực hiện",
        2 => "Đang thực hiện",
        3 => "Đã hoàn thành",
        4 => "Hủy bỏ",
        _ => "Không xác định"
    };

    /// <summary>
    /// 1=AfterProduction (Kiểm tra TP sau sản xuất), 2=AfterOutsourcing (Kiểm tra TP sau gia công)
    /// </summary>
    public int InspectionPurpose { get; set; } = 1;
    public string InspectionPurposeName => InspectionPurpose switch
    {
        1 => "Kiểm tra TP sau sản xuất",
        2 => "Kiểm tra TP sau gia công",
        _ => "Khác"
    };

    /// <summary>
    /// 1=FinishedGood (Thành phẩm), 2=Operation (Công đoạn)
    /// </summary>
    public int InspectionObject { get; set; } = 1;
    public string InspectionObjectName => InspectionObject switch
    {
        1 => "Thành phẩm",
        2 => "Công đoạn",
        _ => "Khác"
    };

    public ulong? ProductionOrderId { get; set; }
    public string? ProductionOrderNo { get; set; }
    public ulong? ProductionOrderOperationId { get; set; }
    public string? OperationName { get; set; }
    public string? StatisticTicketNo { get; set; }

    public string? OutsourcingOrderNo { get; set; }
    public string? OutsourcingSupplierName { get; set; }

    public ulong? ProductId { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public DateTime? ProductionDeadline { get; set; }
    public string? LotNo { get; set; }
    public DateTime? ExpiryDate { get; set; }

    public ulong? RequesterId { get; set; }
    public string? RequesterName { get; set; }
    public ulong? RequestingDepartmentId { get; set; }
    public string? RequestingDepartmentName { get; set; }
    public ulong? AssigneeId { get; set; }
    public string? AssigneeName { get; set; }
    public DateTime InspectionDueDate { get; set; }

    /// <summary>
    /// 1=Low (Thấp), 2=Medium (Vừa), 3=High (Cao)
    /// </summary>
    public int Priority { get; set; } = 2;
    public string PriorityName => Priority switch
    {
        1 => "Thấp",
        2 => "Vừa",
        3 => "Cao",
        _ => "Vừa"
    };

    public decimal RequestedQuantity { get; set; }
    public ulong? UnitId { get; set; }
    public string? UnitName { get; set; }
    public ulong? BaseUnitId { get; set; }
    public string? BaseUnitName { get; set; }
    public decimal ConversionRate { get; set; } = 1m;
    public string? ConversionFormula { get; set; }
    public decimal ConvertedQuantity { get; set; }

    public bool AllowMultipleExecutions { get; set; }
    public string? Description { get; set; }
    public List<string> References { get; set; } = new();

    // Linked inspection execution summary
    public int ExecutionCount { get; set; }
    public int ActiveExecutionCount { get; set; }
    public int CompletedExecutionCount { get; set; }
    public int? SuggestedStatus { get; set; }
    public string? SuggestedStatusReason { get; set; }
    public List<LinkedInspectionExecutionSummaryDto> Executions { get; set; } = new();
}

public class LinkedInspectionExecutionSummaryDto
{
    public ulong Id { get; set; }
    public string ExecutionNo { get; set; } = string.Empty;
    public int InspectionType { get; set; }
    public int Status { get; set; }
    public string? LotNo { get; set; }
    public decimal? SampleSize { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class QualityInspectionRequestFilterDto
{
    public string? Keyword { get; set; }
    public int? Status { get; set; }
    public int? InspectionPurpose { get; set; }
    public int? InspectionObject { get; set; }
    public ulong? RequestingDepartmentId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}

public class QualityInspectionRequestStatusCountsDto
{
    public int All { get; set; }
    public int Pending { get; set; }
    public int InProgress { get; set; }
    public int Completed { get; set; }
    public int Cancelled { get; set; }
}

public class QualityInspectionRequestSaveRequest
{
    public string? RequestNo { get; set; }
    public DateTime RequestDate { get; set; }
    public int Status { get; set; } = 1;

    public int InspectionPurpose { get; set; } = 1;
    public int InspectionObject { get; set; } = 1;

    public ulong? ProductionOrderId { get; set; }
    public string? ProductionOrderNo { get; set; }
    public ulong? ProductionOrderOperationId { get; set; }
    public string? OperationName { get; set; }
    public string? StatisticTicketNo { get; set; }

    public string? OutsourcingOrderNo { get; set; }
    public string? OutsourcingSupplierName { get; set; }

    public ulong? ProductId { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public DateTime? ProductionDeadline { get; set; }
    public string? LotNo { get; set; }
    public DateTime? ExpiryDate { get; set; }

    public ulong? RequesterId { get; set; }
    public string? RequesterName { get; set; }
    public ulong? RequestingDepartmentId { get; set; }
    public string? RequestingDepartmentName { get; set; }
    public ulong? AssigneeId { get; set; }
    public string? AssigneeName { get; set; }
    public DateTime InspectionDueDate { get; set; }
    public int Priority { get; set; } = 2;

    public decimal RequestedQuantity { get; set; }
    public ulong? UnitId { get; set; }
    public string? UnitName { get; set; }
    public ulong? BaseUnitId { get; set; }
    public string? BaseUnitName { get; set; }
    public decimal? ConversionRate { get; set; }
    public string? ConversionFormula { get; set; }
    public decimal? ConvertedQuantity { get; set; }

    public bool AllowMultipleExecutions { get; set; }
    public string? Description { get; set; }
    public List<string>? References { get; set; }
}

public class ChangeInspectionRequestStatusDto
{
    public int Status { get; set; }
    public string? Remark { get; set; }
}

public class CreateExecutionFromInspectionRequestDto
{
    public string? ExecutionNo { get; set; }
    public ulong? InspectionPlanId { get; set; }
    public int? InspectionType { get; set; }
    public decimal? SampleSize { get; set; }
    public string? LotNo { get; set; }
    public string? SerialNo { get; set; }
    public ulong? InspectorId { get; set; }
    public int Status { get; set; } = 1;
    public string? Remark { get; set; }
}

public class CreateExecutionFromRequestResultDto
{
    public InspectionExecutionDto Execution { get; set; } = new();
    public int? SuggestedRequestStatus { get; set; }
    public string? SuggestedStatusReason { get; set; }
}
