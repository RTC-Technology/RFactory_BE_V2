using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace RFactory.Application.Modules.Disassembly.DTOs;

public class DisassemblyStatisticFilterDto
{
    public string? Keyword { get; set; }
    public ulong? DisassemblyOrderId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}

public class DisassemblyDowntimeLogDto
{
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int Minutes { get; set; }
    public string? Reason { get; set; }
}

public class DisassemblyStatisticTicketDto
{
    public ulong Id { get; set; }
    public string TicketNo { get; set; } = string.Empty;
    public DateTime TicketDate { get; set; }
    public ulong DisassemblyOrderId { get; set; }
    public string DisassemblyOrderNo { get; set; } = string.Empty;

    public bool TrackByOperator { get; set; }
    public bool TrackByMachine { get; set; }
    public ulong? ShiftId { get; set; }
    public string? ShiftName { get; set; }
    public ulong? RecorderEmployeeId { get; set; }
    public string? RecorderEmployeeName { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int DowntimeMinutes { get; set; }
    public int ActualDurationMinutes { get; set; }
    public List<DisassemblyDowntimeLogDto> DowntimeLogs { get; set; } = new();
    public string? Remark { get; set; }
    public DateTime CreatedDate { get; set; }

    public List<DisassemblyStatisticLineDto> Lines { get; set; } = new();
}

public class DisassemblyStatisticLineDto
{
    public ulong Id { get; set; }
    public int LineType { get; set; }
    public ulong? SourceItemId { get; set; }
    public ulong? RecoveredItemId { get; set; }
    public ulong ProductId { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public ulong? UnitId { get; set; }
    public string? UnitName { get; set; }

    public decimal Quantity { get; set; }
    public decimal PassedQty { get; set; }

    public ulong? MachineId { get; set; }
    public string? MachineName { get; set; }
    public ulong? EmployeeId { get; set; }
    public string? EmployeeName { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int DowntimeMinutes { get; set; }
    public string? Remark { get; set; }
}

public class SaveDisassemblyStatisticTicketRequest
{
    public string? TicketNo { get; set; }
    public DateTime? TicketDate { get; set; }
    public ulong DisassemblyOrderId { get; set; }
    public bool TrackByOperator { get; set; }
    public bool TrackByMachine { get; set; }
    public ulong? ShiftId { get; set; }
    public ulong? RecorderEmployeeId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int DowntimeMinutes { get; set; }
    public int ActualDurationMinutes { get; set; }
    public List<DisassemblyDowntimeLogDto>? DowntimeLogs { get; set; }
    public string? Remark { get; set; }
    public List<SaveDisassemblyStatisticLineRequest> Lines { get; set; } = new();
}

public class SaveDisassemblyStatisticLineRequest
{
    public int LineType { get; set; } // 1=Source, 2=Recovered
    public ulong? SourceItemId { get; set; }
    public ulong? RecoveredItemId { get; set; }
    public ulong ProductId { get; set; }
    public ulong? UnitId { get; set; }
    public decimal Quantity { get; set; }
    public decimal PassedQty { get; set; }
    public ulong? MachineId { get; set; }
    public ulong? EmployeeId { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int DowntimeMinutes { get; set; }
    public string? Remark { get; set; }
}
