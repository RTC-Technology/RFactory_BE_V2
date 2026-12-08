using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Administration.DTOs;
using RFactory.Application.Modules.Administration.Services;
using RFactory.Infrastructure.Data;
using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.Quality.Services;

/// <summary>
/// Trạng thái kiểm tra chất lượng (KTCL) của Lệnh sản xuất trước khi nhập kho thành phẩm (Guide #8).
/// </summary>
public static class ProductionQcStatus
{
    /// <summary>Chưa kiểm tra (hoặc chưa có phiếu kiểm tra nào kết thúc).</summary>
    public const int NotInspected = 0;

    /// <summary>Đã kiểm tra - Đồng ý nhập kho.</summary>
    public const int Approved = 1;

    /// <summary>Đã kiểm tra - Không đồng ý nhập kho.</summary>
    public const int Rejected = 2;

    // InspectionExecution.Status: 3=Passed, 4=Failed, 5=PartiallyPassed
    private const int ExecutionPassed = 3;
    private const int ExecutionFailed = 4;
    private const int ExecutionPartiallyPassed = 5;

    /// <summary>Nhãn hiển thị của Trạng thái KTCL.</summary>
    public static string Describe(int? status) => status switch
    {
        Approved => "Đã kiểm tra - Đồng ý nhập kho",
        Rejected => "Đã kiểm tra - Không đồng ý nhập kho",
        _ => "Chưa kiểm tra",
    };

    /// <summary>Phiếu kiểm tra đã kết thúc (Đạt / Không đạt / Đạt một phần).</summary>
    public static bool IsCompleted(Entities.InspectionExecution execution)
        => execution.Status is ExecutionPassed or ExecutionFailed or ExecutionPartiallyPassed;

    /// <summary>
    /// Một phiếu kiểm tra được tính là "Đồng ý nhập kho" khi người kiểm tra bật cờ
    /// <c>ApprovedForWarehouse</c>. Nếu chưa bật, phiếu Đạt / Đạt một phần được mặc định cho nhập kho;
    /// phiếu Không đạt thì không.
    /// </summary>
    public static bool IsApprovedForWarehouse(Entities.InspectionExecution execution)
        => execution.ApprovedForWarehouse
           ?? execution.Status is ExecutionPassed or ExecutionPartiallyPassed;

    /// <summary>
    /// Số lượng đã kiểm tra của phiếu: ưu tiên <c>InspectedQuantity</c> người kiểm tra nhập,
    /// sau đó tới cỡ mẫu (<c>SampleSize</c>) đang dùng trên form hiện tại.
    /// </summary>
    public static decimal InspectedQuantityOf(Entities.InspectionExecution execution)
        => execution.InspectedQuantity ?? execution.SampleSize ?? 0m;

    /// <summary>
    /// Áp quy tắc <c>QC.ProductionStatusRule</c> để ra trạng thái KTCL của Lệnh sản xuất.
    /// Không có phiếu kiểm tra nào đã kết thúc thì trả về <see cref="NotInspected"/>.
    /// </summary>
    public static int? ResolveStatus(string? rule, IEnumerable<Entities.InspectionExecution> executions)
    {
        var completed = (executions ?? Enumerable.Empty<Entities.InspectionExecution>())
            .Where(IsCompleted)
            .ToList();

        if (completed.Count == 0) return NotInspected;

        var anyApproved = completed.Any(IsApprovedForWarehouse);

        var effectiveRule = string.IsNullOrWhiteSpace(rule) ? ProductionQcRules.AllApproved : rule.Trim();
        if (!ProductionQcRules.ValidRules.Contains(effectiveRule)) effectiveRule = ProductionQcRules.AllApproved;

        return effectiveRule switch
        {
            ProductionQcRules.AnyApproved => anyApproved ? Approved : Rejected,
            ProductionQcRules.LatestExecution => ResolveByLatest(completed),
            // AllApproved: chỉ đồng ý nhập kho khi tất cả phiếu đã kết thúc đều được đồng ý nhập kho.
            _ => completed.All(IsApprovedForWarehouse) ? Approved : Rejected,
        };
    }

    /// <summary>
    /// Tổng số lượng đã kiểm tra của các phiếu được đồng ý nhập kho - chính là hạn mức
    /// tối đa được phép nhập kho thành phẩm cho Lệnh sản xuất.
    /// </summary>
    public static decimal SumApprovedQuantity(IEnumerable<Entities.InspectionExecution> executions)
        => (executions ?? Enumerable.Empty<Entities.InspectionExecution>())
            .Where(e => IsCompleted(e) && IsApprovedForWarehouse(e))
            .Sum(InspectedQuantityOf);

    private static int ResolveByLatest(IReadOnlyList<Entities.InspectionExecution> completed)
    {
        var latest = completed
            .OrderByDescending(e => e.CompletedAt ?? e.UpdatedDate ?? e.CreatedDate)
            .ThenByDescending(e => e.Id)
            .First();

        return IsApprovedForWarehouse(latest) ? Approved : Rejected;
    }
}

/// <summary>
/// Kết quả đánh giá KTCL của một Lệnh sản xuất: trạng thái + số lượng được phép nhập kho.
/// </summary>
public sealed record ProductionQcEvaluation(
    int? QcStatus,
    decimal ApprovedQuantity,
    int CompletedExecutions,
    int ApprovedExecutions);

/// <summary>
/// Đồng bộ <c>ProductionOrder.QcStatus</c> từ các phiếu kiểm tra chất lượng liên quan
/// theo quy tắc trong Thiết lập hệ thống (<c>QC.ProductionStatusRule</c>).
/// </summary>
public static class ProductionQcStatusSync
{
    /// <summary>
    /// Đánh giá trạng thái KTCL của Lệnh sản xuất từ dữ liệu phiếu kiểm tra hiện có.
    /// </summary>
    public static async Task<ProductionQcEvaluation> EvaluateAsync(
        RFactoryContext context,
        ulong productionOrderId,
        CancellationToken ct = default)
    {
        var settings = await SystemSettingService.ReadQcWarehouseSettingsAsync(context, ct);
        return await EvaluateAsync(context, productionOrderId, settings, ct);
    }

    /// <summary>
    /// Đánh giá trạng thái KTCL với Thiết lập đã đọc sẵn (tránh đọc lại bảng <c>system_setting</c>).
    /// </summary>
    public static async Task<ProductionQcEvaluation> EvaluateAsync(
        RFactoryContext context,
        ulong productionOrderId,
        QcWarehouseSettingsDto settings,
        CancellationToken ct = default)
    {
        var executions = await context.InspectionExecutions
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.ProductionOrderId == productionOrderId)
            .ToListAsync(ct);

        var completed = executions.Where(ProductionQcStatus.IsCompleted).ToList();
        var approved = completed.Where(ProductionQcStatus.IsApprovedForWarehouse).ToList();

        return new ProductionQcEvaluation(
            ProductionQcStatus.ResolveStatus(settings.ProductionStatusRule, executions),
            ProductionQcStatus.SumApprovedQuantity(executions),
            completed.Count,
            approved.Count);
    }

    /// <summary>
    /// Tính lại và ghi <c>ProductionOrder.QcStatus</c>. Chỉ chạy khi bật "Kiểm tra chất lượng trước khi
    /// nhập kho" - khi tắt, trạng thái do người dùng cập nhật tay (bulk update) được giữ nguyên.
    /// </summary>
    /// <returns>Trạng thái KTCL sau khi đồng bộ (null nếu không tìm thấy lệnh sản xuất).</returns>
    public static async Task<int?> SyncAsync(
        RFactoryContext context,
        ulong productionOrderId,
        string? actor,
        CancellationToken ct = default)
    {
        if (productionOrderId == 0) return null;

        var order = await context.ProductionOrders
            .FirstOrDefaultAsync(o => o.Id == productionOrderId && !o.IsDeleted, ct);

        if (order is null) return null;

        var settings = await SystemSettingService.ReadQcWarehouseSettingsAsync(context, ct);
        if (!settings.RequireBeforeWarehouseReceipt) return order.QcStatus;

        var evaluation = await EvaluateAsync(context, productionOrderId, settings, ct);
        var target = evaluation.QcStatus ?? ProductionQcStatus.NotInspected;

        if (order.QcStatus != target)
        {
            order.QcStatus = target;
            order.UpdatedDate = DateTime.UtcNow;
            order.UpdatedBy = string.IsNullOrWhiteSpace(actor) ? "system" : actor;
            await context.SaveChangesAsync(ct);
        }

        return order.QcStatus;
    }
}
