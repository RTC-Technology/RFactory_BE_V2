using System;
using System.Collections.Generic;

namespace RFactory.Application.Modules.Packing.DTOs;

public class PackingOrderFilterDto
{
    public string? Keyword { get; set; }
    public int? Status { get; set; }
    public ulong? FactoryId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}

public class PackingOrderStatusCountsDto
{
    public int All { get; set; }
    public int NotStarted { get; set; }
    public int InProgress { get; set; }
    public int Completed { get; set; }
    public int Paused { get; set; }
    public int Cancelled { get; set; }
}

public class PackingReferenceDto
{
    public string DocType { get; set; } = string.Empty;
    public string DocNo { get; set; } = string.Empty;
    public ulong? DocId { get; set; }
}

public class PackingOrderDto
{
    public ulong Id { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }

    public string SourceType { get; set; } = "PRODUCTION_ORDER";
    public ulong? ProductionOrderId { get; set; }
    public string? ProductionOrderNo { get; set; }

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
    public List<PackingReferenceDto> References { get; set; } = new();

    public decimal OverallProgressPercent { get; set; }
    public int TotalPackages { get; set; }
    public int PackedPackages { get; set; }
    public int UnpackedPackages { get; set; }
    public int PassedPackages { get; set; }
    public int FailedPackages { get; set; }
    public int PrintedPackages { get; set; }

    public DateTime CreatedDate { get; set; }
    public string? CreatedBy { get; set; }

    public List<PackingOrderPrePackItemDto> PrePackItems { get; set; } = new();
    public List<PackingOrderMaterialDto> Materials { get; set; } = new();
    public List<PackingOrderPackageDto> Packages { get; set; } = new();
    public List<PackingExecutionLogDto> ExecutionLogs { get; set; } = new();
    public List<PackingEmployeeProgressDto> EmployeeProgress { get; set; } = new();
    public List<string> VarianceWarnings { get; set; } = new();
}

public class PackingOrderPrePackItemDto
{
    public ulong Id { get; set; }
    public ulong PackingOrderId { get; set; }
    public ulong? SourceProductionOrderId { get; set; }
    public string? SourceProductionOrderNo { get; set; }

    public ulong ProductId { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }

    public ulong PrePackUnitId { get; set; }
    public string? PrePackUnitName { get; set; }

    public string? LotNo { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }

    public decimal PrePackQty { get; set; }
    public ulong? PackingBomId { get; set; }
    public string? PackingBomCode { get; set; }
    public ulong? PackUnitId { get; set; }
    public string? PackUnitName { get; set; }

    public decimal ConversionRate { get; set; }
    public decimal? MinConversionRate { get; set; }
    public decimal? MaxConversionRate { get; set; }

    public decimal PlannedPackQty { get; set; }
    public decimal? MinPackQty { get; set; }
    public decimal? MaxPackQty { get; set; }

    public decimal AllocatedActualPrePackQty { get; set; }
    public int PackedCount { get; set; }
    public int SortOrder { get; set; }
}

public class PackingOrderMaterialDto
{
    public ulong Id { get; set; }
    public ulong PackingOrderId { get; set; }
    public ulong? PrePackItemId { get; set; }
    public ulong? SourceProductId { get; set; }
    public string? SourceProductCode { get; set; }
    public string? SourceProductName { get; set; }
    public string? LotNo { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }

    public ulong MaterialProductId { get; set; }
    public string? MaterialCode { get; set; }
    public string? MaterialName { get; set; }
    public ulong? UnitId { get; set; }
    public string? UnitName { get; set; }

    public decimal BomRatePerPack { get; set; }
    public decimal FixedWastage { get; set; }
    public decimal WastageRatePercent { get; set; }

    public decimal StandardQty { get; set; }
    public decimal WastageQty { get; set; }
    public decimal RequiredQty { get; set; }
    public decimal IssuedQty { get; set; }
    public decimal RemainingQty => Math.Max(0m, RequiredQty - IssuedQty);
    public int SortOrder { get; set; }
    public string? Remark { get; set; }
}

public class PackingOrderPackageDto
{
    public ulong Id { get; set; }
    public ulong PackingOrderId { get; set; }
    public ulong PrePackItemId { get; set; }
    public int SequenceNo { get; set; }

    public string PackageCode { get; set; } = string.Empty;
    public string? BarcodePayload { get; set; }

    public ulong ProductId { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public ulong? PrePackUnitId { get; set; }
    public string? PrePackUnitName { get; set; }
    public ulong? PackUnitId { get; set; }
    public string? PackUnitName { get; set; }
    public string? LotNo { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }

    public decimal ExpectedPrePackQty { get; set; }
    public decimal ActualPrePackQty { get; set; }

    public int PackingStatus { get; set; }
    public int QcStatus { get; set; }

    public bool IsPrinted { get; set; }
    public DateTime? PrintedAt { get; set; }
    public int PrintCount { get; set; }

    public ulong? PackedByEmployeeId { get; set; }
    public string? PackedByEmployeeName { get; set; }
    public DateTime? PackedAt { get; set; }
    public int? DurationSeconds { get; set; }
    public ulong? GoodsReceiptId { get; set; }
}

public class PackingExecutionLogDto
{
    public ulong Id { get; set; }
    public ulong PackingOrderId { get; set; }
    public ulong PrePackItemId { get; set; }
    public ulong PackageId { get; set; }
    public string? PackageCode { get; set; }
    public ulong EmployeeId { get; set; }
    public string? EmployeeName { get; set; }
    public DateTime RecordedAt { get; set; }
    public int DurationSeconds { get; set; }
    public decimal ActualPrePackQty { get; set; }
    public int QcResult { get; set; }
    public string? ScanPayload { get; set; }
    public string? Remark { get; set; }
}

public class PackingEmployeeProgressDto
{
    public ulong EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public int PackedPackageCount { get; set; }
    public int PassCount { get; set; }
    public int FailCount { get; set; }
    public decimal ActualPrePackTotal { get; set; }
    public int TotalDurationSeconds { get; set; }
}

public class SavePackingOrderRequest
{
    public string? OrderNo { get; set; }
    public DateTime? OrderDate { get; set; }
    public string SourceType { get; set; } = "PRODUCTION_ORDER";
    public ulong? ProductionOrderId { get; set; }
    public string? ProductionOrderNo { get; set; }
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
    public List<PackingReferenceDto>? References { get; set; }
    public List<SavePackingOrderPrePackItemRequest> PrePackItems { get; set; } = new();
    public List<SavePackingOrderMaterialRequest>? Materials { get; set; }
    public List<UpdatePackageActualQtyRequest>? PackageActualQtys { get; set; }
}

public class SavePackingOrderPrePackItemRequest
{
    public ulong? Id { get; set; }
    public ulong? SourceProductionOrderId { get; set; }
    public string? SourceProductionOrderNo { get; set; }
    public ulong ProductId { get; set; }
    public ulong PrePackUnitId { get; set; }
    public string? LotNo { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public decimal PrePackQty { get; set; }
    public ulong? PackingBomId { get; set; }
    public ulong? PackUnitId { get; set; }
    public decimal ConversionRate { get; set; }
    public decimal? MinConversionRate { get; set; }
    public decimal? MaxConversionRate { get; set; }
    public int SortOrder { get; set; }
}

public class SavePackingOrderMaterialRequest
{
    public ulong MaterialProductId { get; set; }
    public ulong? SourceProductId { get; set; }
    public ulong? UnitId { get; set; }
    public string? LotNo { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public decimal BomRatePerPack { get; set; }
    public decimal FixedWastage { get; set; }
    public decimal WastageRatePercent { get; set; }
    public decimal StandardQty { get; set; }
    public decimal WastageQty { get; set; }
    public decimal RequiredQty { get; set; }
    public string? Remark { get; set; }
}

public class UpdatePackageActualQtyRequest
{
    public ulong PackageId { get; set; }
    public decimal ActualPrePackQty { get; set; }
}

public class ReallocatePackageQtyRequest
{
    public ulong PackageId { get; set; }
    public decimal NewActualPrePackQty { get; set; }
}

public class ChangePackingOrderStatusRequest
{
    public int Status { get; set; }
}

public class RecordPackingResultsRequest
{
    public ulong EmployeeId { get; set; }
    public int DurationSeconds { get; set; }
    public List<RecordPackingResultLineRequest> Lines { get; set; } = new();
}

public class RecordPackingResultLineRequest
{
    public ulong? PackageId { get; set; }
    public string? PackageCode { get; set; }
    public decimal? ActualPrePackQty { get; set; }
    public int QcResult { get; set; } = 1; // 1=Đạt, 2=Lỗi
    public string? ScanPayload { get; set; }
    public string? Remark { get; set; }
}

public class MarkPackagesPrintedRequest
{
    public List<ulong> PackageIds { get; set; } = new();
}

public class CreatePackingGoodsIssueRequest
{
    public ulong WarehouseId { get; set; }
    public DateTime? RequiredDate { get; set; }
    public string? Remark { get; set; }
}

public class CreatePackingGoodsReceiptRequest
{
    public ulong WarehouseId { get; set; }
    public DateTime? ReceiptDate { get; set; }
    public string? Remark { get; set; }
}

public class PackingWarehouseDocCreatedDto
{
    public ulong DocumentId { get; set; }
    public string DocumentNo { get; set; } = string.Empty;
    public int LineCount { get; set; }
    public decimal TotalQuantity { get; set; }
}
