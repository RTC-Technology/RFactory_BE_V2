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
    /// <para>
    /// Luồng ghi phiếu phải tự gọi <see cref="LockProductionOrderAsync"/> ngay đầu transaction rồi
    /// mới gọi hàm này (hàm này cần đọc dữ liệu để quy đổi tham chiếu, không thể tự khoá trước).
    /// </para>
    /// </summary>
    Task<Result> ValidateProductionReceiptForReferenceAsync(
        string? referenceType,
        ulong? referenceId,
        decimal receiptQuantity,
        ulong? excludeReceiptId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Quy đổi cặp <c>ReferenceType</c>/<c>ReferenceId</c> của Phiếu nhập kho thành phẩm ra Lệnh sản xuất.
    /// Dùng để biết phải khoá dòng Lệnh sản xuất nào <b>trước khi</b> mở transaction ghi phiếu.
    /// </summary>
    Task<ulong?> ResolveProductionOrderIdAsync(
        string? referenceType,
        ulong? referenceId,
        CancellationToken ct = default);

    /// <summary>
    /// Khoá dòng Lệnh sản xuất (<c>SELECT ... FOR UPDATE</c>) trong transaction hiện tại.
    /// <para>
    /// Phải gọi bên trong transaction và <b>trước mọi câu SELECT khác</b> của nghiệp vụ: khoá dòng
    /// lệnh sản xuất là điểm hẹn của mọi Phiếu nhập kho thành phẩm cùng lệnh, nên người thứ hai
    /// chờ tới khi người đầu commit rồi mới đọc số lượng đã nhập — nếu không, hai phiếu lập đồng
    /// thời sẽ cùng đọc ra số lượng còn lại cũ và cùng lọt qua cổng.
    /// </para>
    /// Ngoài transaction (hoặc với provider không phải CSDL quan hệ, ví dụ InMemory khi test) thì
    /// không làm gì: khoá không có transaction sẽ chết ngay sau câu lệnh.
    /// </summary>
    Task LockProductionOrderAsync(ulong? productionOrderId, CancellationToken ct = default);

    /// <summary>
    /// Dựng dữ liệu gợi ý Phiếu nhập kho thành phẩm từ một Phiếu kiểm tra chất lượng.
    /// </summary>
    Task<Result<GoodsReceiptQcPrefillDto>> BuildPrefillAsync(ulong inspectionExecutionId, CancellationToken ct = default);
}
