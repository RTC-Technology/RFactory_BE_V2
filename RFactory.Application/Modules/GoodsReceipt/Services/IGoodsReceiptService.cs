using RFactory.Application.Modules.GoodsReceipt.DTOs;
using RFactory.Application.Modules.PurchaseOrder.DTOs;
using RFactory.Shared.Results;

namespace RFactory.Application.Modules.GoodsReceipt.Services;

public interface IGoodsReceiptService
{
    Task<List<GoodsReceiptDto>> GetAllAsync(CancellationToken ct = default);
    Task<GoodsReceiptDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
    Task<Result<GoodsReceiptDto>> CreateAsync(GoodsReceiptRequest request, CancellationToken ct = default);
    Task<Result<GoodsReceiptDto>> UpdateAsync(ulong id, GoodsReceiptRequest request, CancellationToken ct = default);
    Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    Task<Result<GoodsReceiptDto>> ApprovedAsync(ulong id, GoodsReceiptRequest request, CancellationToken ct = default);

    /// <summary>
    /// Dựng dữ liệu gợi ý Phiếu nhập kho thành phẩm từ một Phiếu kiểm tra chất lượng
    /// đã "Đồng ý nhập kho" (Guide #8).
    /// </summary>
    Task<Result<GoodsReceiptQcPrefillDto>> BuildFromQcAsync(ulong inspectionExecutionId, CancellationToken ct = default);
}
