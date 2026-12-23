using System;
using System.Collections.Generic;

namespace RFactory.Application.Modules.Disassembly.DTOs;

public class DisassemblyOrderFilterDto
{
    public string? Keyword { get; set; }
    public int? Status { get; set; }
    public string? SourceType { get; set; }
    public ulong? FactoryId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}

public class DisassemblyOrderStatusCountsDto
{
    public int All { get; set; }
    public int NotStarted { get; set; }
    public int InProgress { get; set; }
    public int Completed { get; set; }
    public int Paused { get; set; }
    public int Cancelled { get; set; }
}

public class DisassemblyReferenceDto
{
    public string DocType { get; set; } = string.Empty;
    public string DocNo { get; set; } = string.Empty;
    public ulong? DocId { get; set; }
}

public class DisassemblySourceDemandLineDto
{
    public string SourceDocType { get; set; } = string.Empty;
    public ulong SourceDocId { get; set; }
    public string SourceDocNo { get; set; } = string.Empty;
    public ulong RecoveredProductId { get; set; }
    public string? RecoveredProductCode { get; set; }
    public string? RecoveredProductName { get; set; }
    public ulong? UnitId { get; set; }
    public string? UnitName { get; set; }
    public decimal DemandQty { get; set; }
    public DateTime? DueDate { get; set; }
    public List<DisassemblyBomDto> CandidateBoms { get; set; } = new();
}

public class ComputeOrderFromDemandLineRequest
{
    public string SourceDocType { get; set; } = string.Empty;
    public ulong SourceDocId { get; set; }
    public string SourceDocNo { get; set; } = string.Empty;
    public ulong RecoveredProductId { get; set; }
    public decimal RequestedRecoveredQty { get; set; }
    public ulong DisassemblyBomId { get; set; }
    public DateTime? DueDate { get; set; }
}

public class DisassemblyOrderDto
{
    public ulong Id { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }
    public string SourceType { get; set; } = "MANUAL";
    public ulong? FactoryId { get; set; }
    public string? FactoryCode { get; set; }
    public string? FactoryName { get; set; }
    public ulong? AssigneeEmployeeId { get; set; }
    public string? AssigneeEmployeeName { get; set; }

    public int DurationMinutes { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }

    public int Priority { get; set; }
    public int Status { get; set; }
    public int ApprovalStatus { get; set; }
    public string? Description { get; set; }
    public List<DisassemblyReferenceDto> References { get; set; } = new();

    public decimal DisassemblyProgressPercent { get; set; }
    public decimal RecoveryProgressPercent { get; set; }
    public DateTime? ActualStartTime { get; set; }
    public DateTime? ActualEndTime { get; set; }
    public int ActualDurationMinutes { get; set; }
    public int ActualDowntimeMinutes { get; set; }

    public DateTime CreatedDate { get; set; }
    public string? CreatedBy { get; set; }

    public List<DisassemblyOrderSourceItemDto> SourceItems { get; set; } = new();
    public List<DisassemblyOrderRecoveredItemDto> RecoveredItems { get; set; } = new();
    public List<DisassemblyOrderOperationDto> Operations { get; set; } = new();
    public List<DisassemblyStatisticTicketDto> StatisticTickets { get; set; } = new();
}

public class DisassemblyOrderSourceItemDto
{
    public ulong Id { get; set; }
    public ulong DisassemblyOrderId { get; set; }
    public string? SourceDocType { get; set; }
    public ulong? SourceDocId { get; set; }
    public string? SourceDocNo { get; set; }
    public ulong SourceProductId { get; set; }
    public string? SourceProductCode { get; set; }
    public string? SourceProductName { get; set; }
    public ulong UnitId { get; set; }
    public string? UnitName { get; set; }
    public ulong? BaseUnitId { get; set; }
    public string? BaseUnitName { get; set; }
    public decimal ConversionRate { get; set; }
    public string? ConversionFormula { get; set; }
    public decimal SourceQty { get; set; }
    public decimal BaseSourceQty { get; set; }
    public ulong? DisassemblyBomId { get; set; }
    public string? DisassemblyBomCode { get; set; }
    public int BomType { get; set; }
    public ulong? RoutingId { get; set; }
    public int IssueStatus { get; set; }
    public decimal IssuedQty { get; set; }
    public decimal DisassembledQty { get; set; }
    public decimal PassedDisassembledQty { get; set; }
    public decimal ProgressPercent => SourceQty > 0 ? Math.Round(DisassembledQty / SourceQty * 100m, 2) : 0m;
    public int SortOrder { get; set; }
}

public class DisassemblyOrderRecoveredItemDto
{
    public ulong Id { get; set; }
    public ulong DisassemblyOrderId { get; set; }
    public ulong SourceItemId { get; set; }
    public ulong RecoveredProductId { get; set; }
    public string? RecoveredProductCode { get; set; }
    public string? RecoveredProductName { get; set; }
    public ulong? UnitId { get; set; }
    public string? UnitName { get; set; }
    public int OutputNature { get; set; }
    public decimal RecoveryRateOrQty { get; set; }
    public decimal PlannedQty { get; set; }
    public decimal ActualRecoveredQty { get; set; }
    public decimal QcPassedQty { get; set; }
    public decimal ReceivedWarehouseQty { get; set; }
    public decimal ProgressPercent => PlannedQty > 0 ? Math.Round(ActualRecoveredQty / PlannedQty * 100m, 2) : 0m;
    public int SortOrder { get; set; }
}

public class DisassemblyOrderOperationDto
{
    public ulong Id { get; set; }
    public ulong SourceItemId { get; set; }
    public ulong? RoutingOperationId { get; set; }
    public string OperationCode { get; set; } = string.Empty;
    public string OperationName { get; set; } = string.Empty;
    public int SequenceNo { get; set; }
    public int Status { get; set; }
}

public class SaveDisassemblyOrderRequest
{
    public string? OrderNo { get; set; }
    public DateTime? OrderDate { get; set; }
    public string SourceType { get; set; } = "MANUAL";
    public ulong? FactoryId { get; set; }
    public ulong? AssigneeEmployeeId { get; set; }
    public int DurationMinutes { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int Priority { get; set; } = 2;
    public int Status { get; set; } = 1;
    public int ApprovalStatus { get; set; } = 1;
    public string? Description { get; set; }
    public List<DisassemblyReferenceDto>? References { get; set; }
    public List<SaveDisassemblyOrderSourceItemRequest> SourceItems { get; set; } = new();
    public List<SaveDisassemblyOrderRecoveredItemRequest>? RecoveredItems { get; set; }
}

public class SaveDisassemblyOrderSourceItemRequest
{
    public ulong? Id { get; set; }
    public string? SourceDocType { get; set; }
    public ulong? SourceDocId { get; set; }
    public string? SourceDocNo { get; set; }
    public ulong SourceProductId { get; set; }
    public ulong UnitId { get; set; }
    public ulong? BaseUnitId { get; set; }
    public decimal ConversionRate { get; set; } = 1m;
    public string? ConversionFormula { get; set; } = "*";
    public decimal SourceQty { get; set; }
    public ulong? DisassemblyBomId { get; set; }
    public ulong? RoutingId { get; set; }
    public int SortOrder { get; set; }
}

public class SaveDisassemblyOrderRecoveredItemRequest
{
    public ulong SourceProductId { get; set; }
    public ulong RecoveredProductId { get; set; }
    public ulong? UnitId { get; set; }
    public int OutputNature { get; set; } = 1;
    public decimal RecoveryRateOrQty { get; set; }
    public decimal PlannedQty { get; set; }
    public int SortOrder { get; set; }
}

public class ChangeDisassemblyStatusRequest
{
    public int Status { get; set; }
    /// <summary>Ask | CompleteAll | KeepAsIs</summary>
    public string OperationCompletionMode { get; set; } = "Ask";
}

public class UpdateDisassemblyOperationStatusRequest
{
    public int Status { get; set; }
}

public class UpdateDisassemblyIssueStatusRequest
{
    public int IssueStatus { get; set; }
}

public class CreateDisassemblyWarehouseDocRequest
{
    public ulong WarehouseId { get; set; }
    public DateTime? DocDate { get; set; }
    public string? Remark { get; set; }
}

public class DisassemblyWarehouseDocResultDto
{
    public ulong DocumentId { get; set; }
    public string DocumentNo { get; set; } = string.Empty;
    public int LineCount { get; set; }
    public decimal TotalQuantity { get; set; }
}
