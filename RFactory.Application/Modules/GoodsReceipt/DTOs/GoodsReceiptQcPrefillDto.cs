using System;

namespace RFactory.Application.Modules.GoodsReceipt.DTOs;

/// <summary>
/// Dữ liệu gợi ý để lập Phiếu nhập kho thành phẩm trực tiếp từ một Phiếu kiểm tra chất lượng
/// đã "Đồng ý nhập kho" (Guide #8 - Nhập kho từ phiếu KTCL).
/// </summary>
public class GoodsReceiptQcPrefillDto
{
    public ulong InspectionExecutionId { get; set; }
    public string? ExecutionNo { get; set; }
    public ulong? ProductionOrderId { get; set; }
    public string? ProductionOrderNo { get; set; }

    public ulong ProductId { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public ulong? UnitId { get; set; }
    public string? UnitName { get; set; }

    /// <summary>Số lượng được phép nhập kho (số lượng đã kiểm tra đạt).</summary>
    public decimal Quantity { get; set; }

    /// <summary>Số lượng đã nhập kho trước đó của Lệnh sản xuất này.</summary>
    public decimal ReceivedQuantity { get; set; }

    /// <summary>Số lượng còn được phép nhập kho = Đã kiểm tra - Đã nhập.</summary>
    public decimal RemainingQuantity { get; set; }

    public string? LotNo { get; set; }

    public bool ApprovedForWarehouse { get; set; }

    /// <summary>0=Chưa kiểm tra, 1=Đồng ý nhập kho, 2=Không đồng ý nhập kho.</summary>
    public int QcStatus { get; set; }
    public string QcStatusName { get; set; } = "Chưa kiểm tra";

    public DateTime? CompletedAt { get; set; }
    public ulong? InspectorId { get; set; }
    public string? Remark { get; set; }

    /// <summary><c>true</c> khi phiếu kiểm tra đủ điều kiện sinh phiếu nhập kho thành phẩm.</summary>
    public bool CanCreateReceipt { get; set; }

    /// <summary>Giải thích lý do khi <see cref="CanCreateReceipt"/> = <c>false</c>.</summary>
    public string? Message { get; set; }
}
