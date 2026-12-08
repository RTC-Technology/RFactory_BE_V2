using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Application.Modules.GoodsReceipt.DTOs;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Infrastructure.Data;
using RFactory.Shared.Results;
using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.GoodsReceipt.Services;

/// <summary>
/// Cổng kiểm soát "Kiểm tra chất lượng trước khi nhập kho thành phẩm" (Guide #8).
/// Mọi luồng tạo/sửa Phiếu nhập kho thành phẩm (<c>ReceiptType = 2</c>) đều phải đi qua đây
/// để bảo đảm Lệnh sản xuất đã được đồng ý nhập kho và số lượng nhập không vượt số lượng đã kiểm tra đạt.
/// </summary>
public class QcWarehouseGateService : IQcWarehouseGateService
{
    /// <summary>GoodsReceipt.ReceiptType = 2: Nhập kho thành phẩm từ sản xuất.</summary>
    private const int ProductionReceiptType = 2;

    /// <summary>
    /// ReferenceType chuẩn của Phiếu nhập kho thành phẩm: <c>ReferenceId</c> là Lệnh sản xuất.
    /// </summary>
    public const string ProductionOrderReferenceType = "ProductionOrder";

    /// <summary>
    /// ReferenceType do bản FE cũ gửi khi lập phiếu từ Phiếu kiểm tra: <c>ReferenceId</c> là
    /// Phiếu kiểm tra chứ không phải Lệnh sản xuất. Chỉ còn dùng để đọc dữ liệu cũ.
    /// </summary>
    public const string InspectionExecutionReferenceType = "InspectionExecution";

    private readonly RFactoryContext _context;

    public QcWarehouseGateService(RFactoryContext context)
    {
        _context = context;
    }

    public async Task<Result> ValidateProductionReceiptAsync(
        ulong? productionOrderId,
        decimal receiptQuantity,
        ulong? excludeReceiptId = null,
        CancellationToken ct = default)
    {
        // Khoá dòng Lệnh sản xuất TRƯỚC mọi câu SELECT (kể cả câu đọc thiết lập): trong
        // REPEATABLE READ, ảnh chụp dữ liệu được chốt ở lần đọc không khoá đầu tiên, nên đọc gì
        // trước khi có khoá là đọc đúng bản cũ mà người lập phiếu trước vừa sửa.
        await LockProductionOrderAsync(productionOrderId, ct);

        var settings = await SystemSettingService.ReadQcWarehouseSettingsAsync(_context, ct);
        return await ValidateAsync(productionOrderId, receiptQuantity, excludeReceiptId, settings, ct);
    }

    /// <inheritdoc />
    public async Task LockProductionOrderAsync(ulong? productionOrderId, CancellationToken ct = default)
    {
        if (productionOrderId is null || productionOrderId.Value == 0) return;

        // Provider không phải CSDL quan hệ (InMemory khi chạy unit test) không có transaction
        // lẫn câu lệnh SQL thô — bỏ qua thay vì làm hỏng luồng kiểm tra.
        if (!_context.Database.IsRelational()) return;

        // Ngoài transaction, khoá InnoDB được nhả ngay khi câu lệnh kết thúc: vô nghĩa.
        if (_context.Database.CurrentTransaction is null) return;

        await _context.Database.ExecuteSqlRawAsync(
            "SELECT `Id` FROM `production_order` WHERE `Id` = {0} FOR UPDATE",
            new object[] { productionOrderId.Value },
            ct);
    }

    public async Task<Result> ValidateProductionReceiptForReferenceAsync(
        string? referenceType,
        ulong? referenceId,
        decimal receiptQuantity,
        ulong? excludeReceiptId = null,
        CancellationToken ct = default)
    {
        var settings = await SystemSettingService.ReadQcWarehouseSettingsAsync(_context, ct);

        // Thiết lập đang tắt: không chặn nhập kho và không cần quy đổi tham chiếu.
        if (!settings.RequireBeforeWarehouseReceipt) return Result.Success();

        var productionOrderId = await ResolveProductionOrderIdAsync(referenceType, referenceId, ct);

        // Phiếu chỉ tham chiếu Phiếu kiểm tra mà không suy ra được Lệnh sản xuất: báo đúng nguyên
        // nhân thay vì để cổng báo "phải chọn Lệnh sản xuất".
        if (productionOrderId is null && IsInspectionExecutionReference(referenceType))
        {
            return Result.Failure(
                $"Không tìm thấy Lệnh sản xuất của Phiếu kiểm tra #{referenceId} để đối chiếu Trạng thái KTCL.");
        }

        return await ValidateAsync(productionOrderId, receiptQuantity, excludeReceiptId, settings, ct);
    }

    /// <summary>
    /// ReferenceType của bản FE cũ: <c>ReferenceId</c> là Phiếu kiểm tra, không phải Lệnh sản xuất.
    /// </summary>
    public static bool IsInspectionExecutionReference(string? referenceType)
        => string.Equals(referenceType?.Trim(), InspectionExecutionReferenceType, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Quy đổi cặp <c>ReferenceType</c>/<c>ReferenceId</c> của Phiếu nhập kho thành phẩm ra Lệnh sản xuất.
    /// Dữ liệu cũ ghi id Phiếu kiểm tra vào <c>ReferenceId</c> vẫn phải quy đổi được, nếu không cổng
    /// sẽ báo "không tìm thấy Lệnh sản xuất" và bỏ sót số lượng đã nhập kho.
    /// </summary>
    public async Task<ulong?> ResolveProductionOrderIdAsync(
        string? referenceType,
        ulong? referenceId,
        CancellationToken ct = default)
    {
        if (referenceId is null || referenceId.Value == 0) return null;

        // ProductionOrder (hoặc để trống): ReferenceId đã là Lệnh sản xuất.
        if (!IsInspectionExecutionReference(referenceType)) return referenceId.Value;

        var execution = await _context.InspectionExecutions
            .AsNoTracking()
            .Where(e => e.Id == referenceId.Value && !e.IsDeleted)
            .Select(e => new { e.ProductionOrderId })
            .FirstOrDefaultAsync(ct);

        return execution?.ProductionOrderId is > 0 ? execution.ProductionOrderId : null;
    }

    private async Task<Result> ValidateAsync(
        ulong? productionOrderId,
        decimal receiptQuantity,
        ulong? excludeReceiptId,
        QcWarehouseSettingsDto settings,
        CancellationToken ct)
    {
        // Thiết lập đang tắt: không chặn nhập kho, giữ nguyên hành vi cũ.
        if (!settings.RequireBeforeWarehouseReceipt) return Result.Success();

        if (productionOrderId is null || productionOrderId.Value == 0)
        {
            return Result.Failure(
                "Phiếu nhập kho thành phẩm phải chọn Lệnh sản xuất để đối chiếu Trạng thái kiểm tra chất lượng (KTCL).");
        }

        var order = await _context.ProductionOrders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == productionOrderId.Value && !o.IsDeleted, ct);

        if (order is null)
        {
            return Result.Failure($"Không tìm thấy Lệnh sản xuất #{productionOrderId.Value} để đối chiếu Trạng thái KTCL.");
        }

        var evaluation = await ProductionQcStatusSync.EvaluateAsync(_context, order.Id, settings, ct);

        // Trạng thái KTCL hiệu lực LUÔN suy ra từ Phiếu kiểm tra. Cột production_order.QcStatus chỉ
        // là bản sao để hiển thị (ProductionQcStatusSync ghi lại sau mỗi lần kiểm tra), nên tin vào
        // nó là mở đường cho một lần sửa tay mở khoá cổng mà không có kết quả kiểm tra nào chống lưng
        // — và lần kiểm tra kế tiếp lại âm thầm ghi đè ngược.
        var effectiveStatus = evaluation.QcStatus ?? ProductionQcStatus.NotInspected;

        if (effectiveStatus != ProductionQcStatus.Approved)
        {
            return Result.Failure(
                $"Lệnh sản xuất '{order.OrderNo}' chưa được đồng ý nhập kho " +
                $"(Trạng thái KTCL: {ProductionQcStatus.Describe(effectiveStatus)}). " +
                "Vui lòng kiểm tra chất lượng và chọn \"Đồng ý nhập kho\" trước khi lập Phiếu nhập kho thành phẩm.");
        }

        // Không có số lượng kiểm tra (dữ liệu cũ) thì chỉ chặn theo trạng thái, không chặn theo số lượng.
        if (evaluation.ApprovedQuantity <= 0) return Result.Success();

        var alreadyReceived = await GetReceivedQuantityAsync(order.Id, excludeReceiptId, ct);
        var allowance = settings.DeductInspectedQtyOnReceipt
            ? evaluation.ApprovedQuantity - alreadyReceived
            : evaluation.ApprovedQuantity;

        if (allowance < 0) allowance = 0;

        if (receiptQuantity > allowance)
        {
            return Result.Failure(
                $"Số lượng nhập kho ({receiptQuantity:#,0.####}) vượt quá số lượng được phép nhập kho ({allowance:#,0.####}). " +
                $"Số lượng đã kiểm tra đạt: {evaluation.ApprovedQuantity:#,0.####}; " +
                $"đã nhập kho trước đó: {alreadyReceived:#,0.####}.");
        }

        return Result.Success();
    }

    public async Task<Result<GoodsReceiptQcPrefillDto>> BuildPrefillAsync(
        ulong inspectionExecutionId,
        CancellationToken ct = default)
    {
        var execution = await _context.InspectionExecutions
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == inspectionExecutionId && !e.IsDeleted, ct);

        if (execution is null)
        {
            return Result<GoodsReceiptQcPrefillDto>.Failure($"Không tìm thấy Phiếu kiểm tra #{inspectionExecutionId}.");
        }

        var settings = await SystemSettingService.ReadQcWarehouseSettingsAsync(_context, ct);

        Entities.ProductionOrder? order = null;
        if (execution.ProductionOrderId is > 0)
        {
            var orderId = execution.ProductionOrderId!.Value;
            order = await _context.ProductionOrders
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == orderId && !o.IsDeleted, ct);
        }

        var productId = execution.ProductId ?? order?.ProductId ?? 0;
        var product = productId == 0
            ? null
            : await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, ct);

        long? unitId = product?.DefaultUnitId;
        if (unitId is null && order?.UnitId is > 0) unitId = (long)order.UnitId!.Value;

        Entities.Unit? unit = null;
        if (unitId is > 0)
        {
            var unitKey = (ulong)unitId.Value;
            unit = await _context.Units.AsNoTracking().FirstOrDefaultAsync(u => u.Id == unitKey, ct);
        }

        var completed = ProductionQcStatus.IsCompleted(execution);
        var approved = ProductionQcStatus.IsApprovedForWarehouse(execution);
        var quantity = ProductionQcStatus.InspectedQuantityOf(execution);
        var received = order is null ? 0m : await GetReceivedQuantityAsync(order.Id, null, ct);
        var remaining = quantity - received;
        if (remaining < 0) remaining = 0;

        string? blockReason = null;
        if (!completed) blockReason = $"Phiếu kiểm tra chưa kết thúc (Trạng thái: {DescribeExecutionStatus(execution.Status)}).";
        else if (!approved) blockReason = "Phiếu kiểm tra chưa được đồng ý nhập kho.";
        else if (quantity <= 0) blockReason = "Phiếu kiểm tra chưa có số lượng đã kiểm tra chất lượng.";
        else if (order is null) blockReason = "Phiếu kiểm tra chưa gắn với Lệnh sản xuất.";
        else if (product is null) blockReason = "Không tìm thấy sản phẩm của phiếu kiểm tra.";
        else if (settings.RequireBeforeWarehouseReceipt && settings.DeductInspectedQtyOnReceipt && remaining <= 0)
            blockReason = "Lệnh sản xuất đã nhập kho đủ số lượng đã kiểm tra chất lượng.";

        return Result<GoodsReceiptQcPrefillDto>.Success(new GoodsReceiptQcPrefillDto
        {
            InspectionExecutionId = execution.Id,
            ExecutionNo = execution.ExecutionNo,
            ProductionOrderId = order?.Id,
            ProductionOrderNo = order?.OrderNo,
            ProductId = productId,
            ProductCode = product?.ProductCode,
            ProductName = product?.ProductName,
            UnitId = unitId is > 0 ? (ulong)unitId.Value : null,
            UnitName = unit?.UnitName,
            Quantity = quantity,
            ReceivedQuantity = received,
            RemainingQuantity = remaining,
            LotNo = execution.LotNo,
            ApprovedForWarehouse = approved,
            QcStatus = approved ? ProductionQcStatus.Approved : ProductionQcStatus.Rejected,
            QcStatusName = ProductionQcStatus.Describe(approved ? ProductionQcStatus.Approved : ProductionQcStatus.Rejected),
            CompletedAt = execution.CompletedAt,
            InspectorId = execution.InspectorId,
            Remark = execution.Remark,
            CanCreateReceipt = blockReason is null,
            Message = blockReason,
        });
    }

    /// <summary>
    /// Tổng số lượng đã nhập kho thành phẩm của một Lệnh sản xuất (theo dòng phiếu nhập kho),
    /// bỏ qua phiếu đang sửa để không tự chặn chính nó.
    /// Phiếu nhập kho do bản FE cũ tạo ghi id Phiếu kiểm tra vào <c>ReferenceId</c>
    /// (<c>ReferenceType = InspectionExecution</c>) nên phải cộng cả những phiếu đó, nếu không
    /// số lượng đã nhập sẽ bị tính thiếu và cho phép nhập vượt số lượng đã kiểm tra đạt.
    /// </summary>
    private async Task<decimal> GetReceivedQuantityAsync(
        ulong productionOrderId,
        ulong? excludeReceiptId,
        CancellationToken ct)
    {
        var referenceId = (long)productionOrderId;

        var executionIds = await _context.InspectionExecutions.AsNoTracking()
            .Where(e => e.ProductionOrderId == productionOrderId && !e.IsDeleted)
            .Select(e => (long)e.Id)
            .ToListAsync(ct);

        // GoodsReceipt.Id là ulong còn GoodsReceiptDetail.GoodsReceiptId là long nên tách 2 truy vấn
        // thay vì join trực tiếp trong LINQ (tránh lỗi suy luận kiểu của EF Core).
        var receiptIds = await _context.GoodsReceipts.AsNoTracking()
            .Where(r => !r.IsDeleted
                        && r.ReceiptType == ProductionReceiptType
                        && (r.ReferenceId == referenceId
                            || (r.ReferenceType == InspectionExecutionReferenceType
                                && r.ReferenceId != null
                                && executionIds.Contains(r.ReferenceId.Value))))
            .Select(r => r.Id)
            .ToListAsync(ct);

        if (receiptIds.Count == 0) return 0m;

        var receiptKeys = receiptIds.Select(id => (long)id).ToList();
        var excludeKey = excludeReceiptId is null || excludeReceiptId.Value == 0
            ? (long?)null
            : (long)excludeReceiptId.Value;

        var quantities = await _context.GoodsReceiptDetails.AsNoTracking()
            .Where(d => !d.IsDeleted && receiptKeys.Contains(d.GoodsReceiptId))
            .Select(d => new { d.GoodsReceiptId, d.Quantity })
            .ToListAsync(ct);

        return quantities
            .Where(q => excludeKey is null || q.GoodsReceiptId != excludeKey.Value)
            .Sum(q => q.Quantity);
    }

    private static string DescribeExecutionStatus(int status) => status switch
    {
        1 => "Chờ kiểm tra",
        2 => "Đang kiểm tra",
        3 => "Đạt",
        4 => "Không đạt",
        5 => "Đạt một phần",
        6 => "Đã hủy",
        _ => "Không xác định",
    };
}
