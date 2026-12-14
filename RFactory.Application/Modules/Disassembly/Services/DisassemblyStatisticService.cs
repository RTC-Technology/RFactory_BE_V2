using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Disassembly.DTOs;
using RFactory.Application.Modules.Quality.Services;
using RFactory.Infrastructure.Data;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Exceptions;

namespace RFactory.Application.Modules.Disassembly.Services;

public class DisassemblyStatisticService : IDisassemblyStatisticService
{
    private readonly RFactoryContext _context;

    public DisassemblyStatisticService(RFactoryContext context)
    {
        _context = context;
    }

    public async Task<List<DisassemblyStatisticTicketDto>> GetAllAsync(DisassemblyStatisticFilterDto? filter = null, CancellationToken ct = default)
    {
        var query = _context.DisassemblyStatisticTickets
            .AsNoTracking()
            .Include(t => t.Lines)
            .AsQueryable();

        if (filter?.DisassemblyOrderId is > 0)
            query = query.Where(t => t.DisassemblyOrderId == filter.DisassemblyOrderId.Value);

        if (filter?.FromDate.HasValue == true)
            query = query.Where(t => t.TicketDate >= filter.FromDate.Value.Date);

        if (filter?.ToDate.HasValue == true)
            query = query.Where(t => t.TicketDate <= filter.ToDate.Value.Date);

        var tickets = await query.OrderByDescending(t => t.TicketDate).ThenByDescending(t => t.Id).ToListAsync(ct);
        var dtos = await HydrateDtosAsync(tickets, ct);

        if (!string.IsNullOrWhiteSpace(filter?.Keyword))
        {
            var kw = filter.Keyword.Trim().ToLowerInvariant();
            dtos = dtos.Where(d =>
                    d.TicketNo.ToLowerInvariant().Contains(kw) ||
                    d.DisassemblyOrderNo.ToLowerInvariant().Contains(kw) ||
                    (d.Remark?.ToLowerInvariant().Contains(kw) ?? false))
                .ToList();
        }

        return dtos;
    }

    public async Task<DisassemblyStatisticTicketDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var ticket = await _context.DisassemblyStatisticTickets
            .AsNoTracking()
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

        if (ticket is null) return null;
        return (await HydrateDtosAsync(new List<DisassemblyStatisticTicket> { ticket }, ct)).First();
    }

    public async Task<string> GetNextTicketNoAsync(CancellationToken ct = default)
    {
        var existing = await _context.DisassemblyStatisticTickets
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(t => t.TicketNo)
            .ToListAsync(ct);

        var maxNum = 0;
        var rx = new Regex(@"^TKTD(\d+)$", RegexOptions.IgnoreCase);
        foreach (var no in existing)
        {
            var m = rx.Match(no ?? string.Empty);
            if (m.Success && int.TryParse(m.Groups[1].Value, out var n) && n > maxNum) maxNum = n;
        }

        return $"TKTD{(maxNum + 1):D5}";
    }

    public async Task<DisassemblyStatisticTicketDto> CreateAsync(
        SaveDisassemblyStatisticTicketRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        var order = await _context.DisassemblyOrders.FirstOrDefaultAsync(o => o.Id == request.DisassemblyOrderId, ct);
        if (order is null) throw new BusinessException($"Không tìm thấy Lệnh tháo dỡ #{request.DisassemblyOrderId}.");
        if (order.Status == 5) throw new BusinessException("Lệnh tháo dỡ đã bị hủy, không thể lập phiếu thống kê.");

        ValidateLines(request);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;
        var ticketNo = string.IsNullOrWhiteSpace(request.TicketNo) ? await GetNextTicketNoAsync(ct) : request.TicketNo.Trim();

        if (await _context.DisassemblyStatisticTickets.IgnoreQueryFilters().AnyAsync(t => t.TicketNo == ticketNo, ct))
            throw new BusinessException($"Số phiếu thống kê '{ticketNo}' đã tồn tại.");

        var duration = request.ActualDurationMinutes > 0
            ? request.ActualDurationMinutes
            : Math.Max(0, (int)(request.EndTime - request.StartTime).TotalMinutes - request.DowntimeMinutes);

        var ticket = new DisassemblyStatisticTicket
        {
            CreatedDate = now,
            CreatedBy = actor,
            TicketNo = ticketNo,
            TicketDate = (request.TicketDate ?? request.StartTime).Date,
            DisassemblyOrderId = order.Id,
            DisassemblyOrderNo = order.OrderNo,
            TrackByOperator = request.TrackByOperator,
            TrackByMachine = request.TrackByMachine,
            ShiftId = request.ShiftId,
            RecorderEmployeeId = request.RecorderEmployeeId,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            DowntimeMinutes = Math.Max(0, request.DowntimeMinutes),
            ActualDurationMinutes = duration,
            DowntimeLogsJson = request.DowntimeLogs is { Count: > 0 } ? JsonSerializer.Serialize(request.DowntimeLogs) : null,
            Remark = request.Remark?.Trim(),
            Lines = BuildLines(request.Lines, actor, now),
        };

        _context.DisassemblyStatisticTickets.Add(ticket);
        await _context.SaveChangesAsync(ct);

        await RecomputeOrderAggregatesAsync(order.Id, actor, now, ct);
        return (await GetByIdAsync(ticket.Id, ct))!;
    }

    public async Task<DisassemblyStatisticTicketDto> UpdateAsync(
        ulong id,
        SaveDisassemblyStatisticTicketRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        var ticket = await _context.DisassemblyStatisticTickets
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

        if (ticket is null) throw new NotFoundException(nameof(DisassemblyStatisticTicket), id);
        ValidateLines(request);

        var actor = string.IsNullOrWhiteSpace(currentUser) ? "system" : currentUser;
        var now = DateTime.UtcNow;

        ticket.TicketDate = (request.TicketDate ?? request.StartTime).Date;
        ticket.TrackByOperator = request.TrackByOperator;
        ticket.TrackByMachine = request.TrackByMachine;
        ticket.ShiftId = request.ShiftId;
        ticket.RecorderEmployeeId = request.RecorderEmployeeId;
        ticket.StartTime = request.StartTime;
        ticket.EndTime = request.EndTime;
        ticket.DowntimeMinutes = Math.Max(0, request.DowntimeMinutes);
        ticket.ActualDurationMinutes = request.ActualDurationMinutes > 0
            ? request.ActualDurationMinutes
            : Math.Max(0, (int)(request.EndTime - request.StartTime).TotalMinutes - request.DowntimeMinutes);
        ticket.DowntimeLogsJson = request.DowntimeLogs is { Count: > 0 } ? JsonSerializer.Serialize(request.DowntimeLogs) : null;
        ticket.Remark = request.Remark?.Trim();
        ticket.UpdatedDate = now;
        ticket.UpdatedBy = actor;

        foreach (var old in ticket.Lines.ToList()) _context.DisassemblyStatisticLines.Remove(old);
        foreach (var line in BuildLines(request.Lines, actor, now))
        {
            line.TicketId = id;
            ticket.Lines.Add(line);
        }

        await _context.SaveChangesAsync(ct);
        await RecomputeOrderAggregatesAsync(ticket.DisassemblyOrderId, actor, now, ct);
        return (await GetByIdAsync(id, ct))!;
    }

    public async Task<DisassemblyStatisticTicketDto> CloneAsync(ulong id, string currentUser, CancellationToken ct = default)
    {
        var source = await _context.DisassemblyStatisticTickets
            .AsNoTracking()
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

        if (source is null) throw new NotFoundException(nameof(DisassemblyStatisticTicket), id);

        var req = new SaveDisassemblyStatisticTicketRequest
        {
            TicketNo = await GetNextTicketNoAsync(ct),
            TicketDate = DateTime.UtcNow.Date,
            DisassemblyOrderId = source.DisassemblyOrderId,
            TrackByOperator = source.TrackByOperator,
            TrackByMachine = source.TrackByMachine,
            ShiftId = source.ShiftId,
            RecorderEmployeeId = source.RecorderEmployeeId,
            StartTime = source.StartTime,
            EndTime = source.EndTime,
            DowntimeMinutes = source.DowntimeMinutes,
            ActualDurationMinutes = source.ActualDurationMinutes,
            Remark = $"{source.Remark} (Bản sao)",
            Lines = source.Lines.Where(l => !l.IsDeleted).Select(l => new SaveDisassemblyStatisticLineRequest
            {
                LineType = l.LineType,
                SourceItemId = l.SourceItemId,
                RecoveredItemId = l.RecoveredItemId,
                ProductId = l.ProductId,
                UnitId = l.UnitId,
                Quantity = l.Quantity,
                PassedQty = l.PassedQty,
                MachineId = l.MachineId,
                EmployeeId = l.EmployeeId,
                StartTime = l.StartTime,
                EndTime = l.EndTime,
                DowntimeMinutes = l.DowntimeMinutes,
                Remark = l.Remark,
            }).ToList(),
        };

        return await CreateAsync(req, currentUser, ct);
    }

    public async Task<bool> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var ticket = await _context.DisassemblyStatisticTickets
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

        if (ticket is null) return false;

        var now = DateTime.UtcNow;
        ticket.IsDeleted = true;
        ticket.UpdatedDate = now;
        foreach (var l in ticket.Lines) { l.IsDeleted = true; l.UpdatedDate = now; }
        await _context.SaveChangesAsync(ct);

        await RecomputeOrderAggregatesAsync(ticket.DisassemblyOrderId, "system", now, ct);
        return true;
    }

    public async Task<byte[]> ExportExcelAsync(DisassemblyStatisticFilterDto? filter = null, CancellationToken ct = default)
    {
        var rows = await GetAllAsync(filter, ct);
        using var wb = new XLWorkbook();

        QualityExcelExportHelper.AddTableSheet(
            wb,
            "Thống kê tháo dỡ",
            new (string, Func<DisassemblyStatisticTicketDto, object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Số phiếu", t => t.TicketNo, null),
                ("Ngày thống kê", t => t.TicketDate, XLAlignmentHorizontalValues.Center),
                ("Số lệnh tháo dỡ", t => t.DisassemblyOrderNo, null),
                ("Người thống kê", t => t.RecorderEmployeeName ?? "", null),
                ("Bắt đầu", t => t.StartTime, XLAlignmentHorizontalValues.Center),
                ("Kết thúc", t => t.EndTime, XLAlignmentHorizontalValues.Center),
                ("Dừng (phút)", t => t.DowntimeMinutes, XLAlignmentHorizontalValues.Right),
                ("Thực tế (phút)", t => t.ActualDurationMinutes, XLAlignmentHorizontalValues.Right),
            },
            rows);

        var lines = rows.SelectMany(t => t.Lines.Select(l => (t.TicketNo, Line: l))).ToList();
        QualityExcelExportHelper.AddTableSheet(
            wb,
            "Chi tiết thống kê",
            new (string, Func<(string TicketNo, DisassemblyStatisticLineDto Line), object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Số phiếu", x => x.TicketNo, null),
                ("Loại dòng", x => x.Line.LineType == 2 ? "TP thu hồi" : "SP tháo dỡ", null),
                ("Mã sản phẩm", x => x.Line.ProductCode ?? "", null),
                ("Tên sản phẩm", x => x.Line.ProductName ?? "", null),
                ("SL đã làm", x => x.Line.Quantity, XLAlignmentHorizontalValues.Right),
                ("SL đạt", x => x.Line.PassedQty, XLAlignmentHorizontalValues.Right),
                ("Nhân viên", x => x.Line.EmployeeName ?? "", null),
                ("Máy móc", x => x.Line.MachineName ?? "", null),
            },
            lines);

        return QualityExcelExportHelper.ToBytes(wb);
    }

    private static void ValidateLines(SaveDisassemblyStatisticTicketRequest request)
    {
        if (request.EndTime < request.StartTime)
            throw new BusinessException("Thời gian kết thúc không được nhỏ hơn thời gian bắt đầu.");
        if (request.DowntimeMinutes < 0)
            throw new BusinessException("Thời lượng dừng không được âm.");
        var elapsedMinutes = (int)Math.Ceiling((request.EndTime - request.StartTime).TotalMinutes);
        if (request.DowntimeMinutes > elapsedMinutes && request.DowntimeMinutes > 0)
            throw new BusinessException($"Thời lượng dừng ({request.DowntimeMinutes} phút) không được vượt quá tổng thời gian ({elapsedMinutes} phút).");

        if (request.Lines is null || request.Lines.Count == 0)
            throw new BusinessException("Phiếu thống kê phải có ít nhất một dòng sản lượng.");
        if (request.Lines.All(l => l.Quantity <= 0))
            throw new BusinessException("Phải có ít nhất một dòng có số lượng sản xuất > 0.");
        foreach (var l in request.Lines)
        {
            if (l.Quantity < 0 || l.PassedQty < 0 || l.PassedQty > l.Quantity)
                throw new BusinessException("Số lượng đạt phải nằm trong khoảng [0 .. SL đã sản xuất].");
        }
    }

    private static List<DisassemblyStatisticLine> BuildLines(
        IEnumerable<SaveDisassemblyStatisticLineRequest> items,
        string actor,
        DateTime now)
    {
        return items.Select(l => new DisassemblyStatisticLine
        {
            CreatedDate = now,
            CreatedBy = actor,
            LineType = l.LineType == 2 ? 2 : 1,
            SourceItemId = l.SourceItemId,
            RecoveredItemId = l.RecoveredItemId,
            ProductId = l.ProductId,
            UnitId = l.UnitId,
            Quantity = l.Quantity,
            PassedQty = l.PassedQty,
            MachineId = l.MachineId,
            EmployeeId = l.EmployeeId,
            StartTime = l.StartTime,
            EndTime = l.EndTime,
            DowntimeMinutes = Math.Max(0, l.DowntimeMinutes),
            Remark = l.Remark?.Trim(),
        }).ToList();
    }

    private async Task RecomputeOrderAggregatesAsync(ulong orderId, string actor, DateTime now, CancellationToken ct)
    {
        var order = await _context.DisassemblyOrders
            .Include(o => o.SourceItems)
            .Include(o => o.RecoveredItems)
            .Include(o => o.StatisticTickets).ThenInclude(t => t.Lines)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct);

        if (order is null) return;

        var allLines = order.StatisticTickets
            .Where(t => !t.IsDeleted)
            .SelectMany(t => t.Lines.Where(l => !l.IsDeleted))
            .ToList();

        foreach (var src in order.SourceItems.Where(s => !s.IsDeleted))
        {
            var matched = allLines.Where(l =>
                l.LineType == 1 &&
                ((l.SourceItemId.HasValue && l.SourceItemId.Value == src.Id) ||
                 (!l.SourceItemId.HasValue && l.ProductId == src.SourceProductId))).ToList();
            src.DisassembledQty = matched.Sum(x => x.Quantity);
            src.PassedDisassembledQty = matched.Sum(x => x.PassedQty);
            src.UpdatedDate = now;
            src.UpdatedBy = actor;
        }

        foreach (var rec in order.RecoveredItems.Where(r => !r.IsDeleted))
        {
            var matched = allLines.Where(l =>
                l.LineType == 2 &&
                ((l.RecoveredItemId.HasValue && l.RecoveredItemId.Value == rec.Id) ||
                 (!l.RecoveredItemId.HasValue && l.ProductId == rec.RecoveredProductId))).ToList();
            rec.ActualRecoveredQty = matched.Sum(x => x.Quantity);
            rec.QcPassedQty = matched.Sum(x => x.PassedQty);
            rec.UpdatedDate = now;
            rec.UpdatedBy = actor;
        }

        var activeSrc = order.SourceItems.Where(s => !s.IsDeleted).ToList();
        var activeRec = order.RecoveredItems.Where(r => !r.IsDeleted).ToList();
        var hasActivity = allLines.Any(l => l.Quantity > 0);
        var srcDone = activeSrc.Count > 0 && activeSrc.All(s => s.DisassembledQty >= s.SourceQty);
        var recDone = activeRec.Count == 0 || activeRec.All(r => r.ActualRecoveredQty >= r.PlannedQty);

        if (order.Status != 5)
        {
            if (srcDone && recDone && hasActivity)
                order.Status = 3; // Completed
            else if (hasActivity && order.Status == 1)
                order.Status = 2; // InProgress
            else if (!hasActivity && (order.Status == 2 || order.Status == 3))
                order.Status = activeSrc.Any(s => s.IssuedQty > 0) ? 2 : 1;
        }

        order.UpdatedDate = now;
        order.UpdatedBy = actor;
        await _context.SaveChangesAsync(ct);
    }

    private async Task<List<DisassemblyStatisticTicketDto>> HydrateDtosAsync(List<DisassemblyStatisticTicket> tickets, CancellationToken ct)
    {
        if (tickets.Count == 0) return new List<DisassemblyStatisticTicketDto>();

        var prodIds = tickets.SelectMany(t => t.Lines).Select(l => l.ProductId).Distinct().ToList();
        var unitIds = tickets.SelectMany(t => t.Lines).Where(l => l.UnitId.HasValue).Select(l => l.UnitId!.Value).Distinct().ToList();
        var empIds = tickets.Where(t => t.RecorderEmployeeId.HasValue).Select(t => t.RecorderEmployeeId!.Value)
            .Concat(tickets.SelectMany(t => t.Lines).Where(l => l.EmployeeId.HasValue).Select(l => l.EmployeeId!.Value))
            .Distinct().ToList();
        var macIds = tickets.SelectMany(t => t.Lines).Where(l => l.MachineId.HasValue).Select(l => l.MachineId!.Value).Distinct().ToList();
        var shiftIds = tickets.Where(t => t.ShiftId.HasValue).Select(t => t.ShiftId!.Value).Distinct().ToList();

        var products = await _context.Products.AsNoTracking().Where(p => prodIds.Contains(p.Id))
            .Select(p => new { p.Id, p.ProductCode, p.ProductName }).ToDictionaryAsync(p => p.Id, ct);
        var units = await _context.Units.AsNoTracking().Where(u => unitIds.Contains(u.Id))
            .Select(u => new { u.Id, u.UnitName }).ToDictionaryAsync(u => u.Id, ct);
        var employees = await _context.Employees.AsNoTracking().Where(e => empIds.Contains(e.Id))
            .Select(e => new { e.Id, Name = e.FullName ?? e.EmployeeCode }).ToDictionaryAsync(e => e.Id, ct);
        var machines = await _context.Machines.AsNoTracking().Where(m => macIds.Contains(m.Id))
            .Select(m => new { m.Id, m.MachineName }).ToDictionaryAsync(m => m.Id, ct);
        var shifts = await _context.Shifts.AsNoTracking().Where(s => shiftIds.Contains(s.Id))
            .Select(s => new { s.Id, s.ShiftName }).ToDictionaryAsync(s => s.Id, ct);

        return tickets.Select(t =>
        {
            shifts.TryGetValue(t.ShiftId ?? 0, out var sh);
            employees.TryGetValue(t.RecorderEmployeeId ?? 0, out var recEmp);

            List<DisassemblyDowntimeLogDto> dowLogs;
            try { dowLogs = string.IsNullOrWhiteSpace(t.DowntimeLogsJson) ? new() : JsonSerializer.Deserialize<List<DisassemblyDowntimeLogDto>>(t.DowntimeLogsJson) ?? new(); }
            catch { dowLogs = new(); }

            return new DisassemblyStatisticTicketDto
            {
                Id = t.Id,
                TicketNo = t.TicketNo,
                TicketDate = t.TicketDate,
                DisassemblyOrderId = t.DisassemblyOrderId,
                DisassemblyOrderNo = t.DisassemblyOrderNo,
                TrackByOperator = t.TrackByOperator,
                TrackByMachine = t.TrackByMachine,
                ShiftId = t.ShiftId,
                ShiftName = sh?.ShiftName,
                RecorderEmployeeId = t.RecorderEmployeeId,
                RecorderEmployeeName = recEmp?.Name,
                StartTime = t.StartTime,
                EndTime = t.EndTime,
                DowntimeMinutes = t.DowntimeMinutes,
                ActualDurationMinutes = t.ActualDurationMinutes,
                DowntimeLogs = dowLogs,
                Remark = t.Remark,
                CreatedDate = t.CreatedDate,
                Lines = t.Lines.Where(l => !l.IsDeleted).Select(l =>
                {
                    products.TryGetValue(l.ProductId, out var pr);
                    units.TryGetValue(l.UnitId ?? 0, out var u);
                    employees.TryGetValue(l.EmployeeId ?? 0, out var emp);
                    machines.TryGetValue(l.MachineId ?? 0, out var mac);
                    return new DisassemblyStatisticLineDto
                    {
                        Id = l.Id,
                        LineType = l.LineType,
                        SourceItemId = l.SourceItemId,
                        RecoveredItemId = l.RecoveredItemId,
                        ProductId = l.ProductId,
                        ProductCode = pr?.ProductCode,
                        ProductName = pr?.ProductName,
                        UnitId = l.UnitId,
                        UnitName = u?.UnitName,
                        Quantity = l.Quantity,
                        PassedQty = l.PassedQty,
                        MachineId = l.MachineId,
                        MachineName = mac?.MachineName,
                        EmployeeId = l.EmployeeId,
                        EmployeeName = emp?.Name,
                        StartTime = l.StartTime,
                        EndTime = l.EndTime,
                        DowntimeMinutes = l.DowntimeMinutes,
                        Remark = l.Remark,
                    };
                }).ToList(),
            };
        }).ToList();
    }
}
