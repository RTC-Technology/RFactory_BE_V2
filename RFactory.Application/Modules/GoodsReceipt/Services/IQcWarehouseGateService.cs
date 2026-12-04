using System.Threading;
using System.Threading.Tasks;
using RFactory.Application.Modules.GoodsReceipt.DTOs;
using RFactory.Shared.Results;

namespace RFactory.Application.Modules.GoodsReceipt.Services;

/// <summary>
/// Cổng kiểm soát KTCL trước khi nhập kho thành phẩm (Guide #8).
/// Tách khỏi <see cref="IGoodsReceiptService"/> để dùng lại được cho các luồng khác
/// (tự động sinh phiếu nhập kho, kiểm tra trước khi lưu, ...).
/// </summary>
public interface IQcWarehouseGateService
{
    /// <summary>
    /// Kiểm tra một Phiếu nhập kho thành phẩm (<c>ReceiptType = 2</c>) có được phép lưu hay không:
    /// Lệnh sản xuất phải ở trạng thái "Đồng ý nhập kho" và số lượng nhập không vượt số lượng đã kiểm tra đạt.
    /// Trả về <see cref="Result.Success"/> khi Thiết lập "KTCL trước nhập kho" đang tắt.
    /// </summary>
    Task<Result> ValidateProductionReceiptAsync(
        ulong? productionOrderId,
        decimal receiptQuantity,
        ulong? excludeReceiptId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Như <see cref="ValidateProductionReceiptAsync"/> nhưng nhận đúng cặp
    /// <c>ReferenceType</c>/<c>ReferenceId</c> đang lưu trên Phiếu nhập kho thành phẩm để cổng tự
    /// quy đổi ra Lệnh sản xuất. Hợp đồng dữ liệu: <c>ProductionOrder</c> (hoặc để trống) thì
    /// <c>ReferenceId</c> chính là Lệnh sản xuất; <c>InspectionExecution</c> là cách bản FE cũ ghi
    /// (ReferenceId là Phiếu kiểm tra) và vẫn phải suy ra được Lệnh sản xuất, nếu không số lượng
    /// đã nhập kho trước đó sẽ bị bỏ sót khi giảm trừ.
    /// </summary>
    Task<Result> ValidateProductionReceiptForReferenceAsync(
        string? referenceType,
        ulong? referenceId,
        decimal receiptQuantity,
        ulong? excludeReceiptId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Dựng dữ liệu gợi ý Phiếu nhập kho thành phẩm từ một Phiếu kiểm tra chất lượng.
    /// </summary>
    Task<Result<GoodsReceiptQcPrefillDto>> BuildPrefillAsync(ulong inspectionExecutionId, CancellationToken ct = default);
}
