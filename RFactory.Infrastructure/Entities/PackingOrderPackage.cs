#nullable disable
using System;

namespace RFactory.Infrastructure.Entities;

/// <summary>
/// Sản phẩm đóng gói (1 dòng = 1 mã định danh đơn vị đóng gói {FactoryCode}-{OrderNo}-{STT}).
/// </summary>
public partial class PackingOrderPackage
{
    public ulong Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime? UpdatedDate { get; set; }
    public string UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }

    public ulong PackingOrderId { get; set; }
    public ulong PrePackItemId { get; set; }
    public int SequenceNo { get; set; }

    public string PackageCode { get; set; } = string.Empty;
    public string BarcodePayload { get; set; }

    public ulong ProductId { get; set; }
    public ulong? PrePackUnitId { get; set; }
    public ulong? PackUnitId { get; set; }
    public string LotNo { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }

    public decimal ExpectedPrePackQty { get; set; }
    public decimal ActualPrePackQty { get; set; }

    /// <summary>0=Chưa đóng gói, 1=Đã đóng gói</summary>
    public int PackingStatus { get; set; }

    /// <summary>0=Chưa đánh giá, 1=Đạt, 2=Lỗi</summary>
    public int QcStatus { get; set; }

    public bool IsPrinted { get; set; }
    public DateTime? PrintedAt { get; set; }
    public int PrintCount { get; set; }

    public ulong? PackedByEmployeeId { get; set; }
    public DateTime? PackedAt { get; set; }
    public int? DurationSeconds { get; set; }

    public ulong? GoodsReceiptId { get; set; }
}
