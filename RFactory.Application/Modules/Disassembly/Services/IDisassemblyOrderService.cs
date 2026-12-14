using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RFactory.Application.Modules.Disassembly.DTOs;

namespace RFactory.Application.Modules.Disassembly.Services;

public interface IDisassemblyOrderService
{
    Task<List<DisassemblyOrderDto>> GetAllAsync(DisassemblyOrderFilterDto? filter = null, CancellationToken ct = default);
    Task<DisassemblyOrderStatusCountsDto> GetStatusCountsAsync(DisassemblyOrderFilterDto? filter = null, CancellationToken ct = default);
    Task<DisassemblyOrderDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
    Task<string> GetNextOrderNoAsync(CancellationToken ct = default);

    Task<List<DisassemblySourceDemandLineDto>> GetSourceDemandsAsync(string sourceType, List<ulong> sourceIds, CancellationToken ct = default);
    Task<SaveDisassemblyOrderRequest> ComputeOrderFromDemandsAsync(string sourceType, List<ComputeOrderFromDemandLineRequest> lines, CancellationToken ct = default);

    Task<DisassemblyOrderDto> CreateAsync(SaveDisassemblyOrderRequest request, string currentUser, CancellationToken ct = default);
    Task<DisassemblyOrderDto> UpdateAsync(ulong id, SaveDisassemblyOrderRequest request, string currentUser, CancellationToken ct = default);
    Task<DisassemblyOrderDto> ChangeStatusAsync(ulong id, ChangeDisassemblyStatusRequest request, string currentUser, CancellationToken ct = default);
    Task<DisassemblyOrderDto> UpdateOperationStatusAsync(ulong orderId, ulong operationId, int status, string currentUser, CancellationToken ct = default);
    Task<DisassemblyOrderDto> UpdateSourceIssueStatusAsync(ulong orderId, ulong sourceItemId, int issueStatus, string currentUser, CancellationToken ct = default);
    Task<bool> DeleteAsync(ulong id, CancellationToken ct = default);

    Task<DisassemblyWarehouseDocResultDto> CreateGoodsIssueAsync(ulong id, CreateDisassemblyWarehouseDocRequest request, string currentUser, CancellationToken ct = default);
    Task<DisassemblyWarehouseDocResultDto> CreateQcRequestAsync(ulong id, string currentUser, CancellationToken ct = default);
    Task<DisassemblyWarehouseDocResultDto> CreateGoodsReceiptAsync(ulong id, CreateDisassemblyWarehouseDocRequest request, string currentUser, CancellationToken ct = default);

    Task<byte[]> ExportExcelAsync(DisassemblyOrderFilterDto? filter = null, CancellationToken ct = default);
}

public interface IDisassemblyStatisticService
{
    Task<List<DisassemblyStatisticTicketDto>> GetAllAsync(DisassemblyStatisticFilterDto? filter = null, CancellationToken ct = default);
    Task<DisassemblyStatisticTicketDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
    Task<string> GetNextTicketNoAsync(CancellationToken ct = default);
    Task<DisassemblyStatisticTicketDto> CreateAsync(SaveDisassemblyStatisticTicketRequest request, string currentUser, CancellationToken ct = default);
    Task<DisassemblyStatisticTicketDto> UpdateAsync(ulong id, SaveDisassemblyStatisticTicketRequest request, string currentUser, CancellationToken ct = default);
    Task<DisassemblyStatisticTicketDto> CloneAsync(ulong id, string currentUser, CancellationToken ct = default);
    Task<bool> DeleteAsync(ulong id, CancellationToken ct = default);
    Task<byte[]> ExportExcelAsync(DisassemblyStatisticFilterDto? filter = null, CancellationToken ct = default);
}
