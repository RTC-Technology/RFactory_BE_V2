using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RFactory.Application.Modules.Packing.DTOs;

namespace RFactory.Application.Modules.Packing.Services;

public interface IPackingOrderService
{
    Task<List<PackingOrderDto>> GetAllAsync(PackingOrderFilterDto? filter = null, CancellationToken ct = default);
    Task<PackingOrderStatusCountsDto> GetStatusCountsAsync(PackingOrderFilterDto? filter = null, CancellationToken ct = default);
    Task<PackingOrderDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
    Task<string> GetNextOrderNoAsync(CancellationToken ct = default);

    Task<SavePackingOrderRequest> PrefillFromProductionOrdersAsync(List<ulong> productionOrderIds, CancellationToken ct = default);
    Task<PackingOrderDto> CreateAsync(SavePackingOrderRequest request, string currentUser, CancellationToken ct = default);
    Task<PackingOrderDto> UpdateAsync(ulong id, SavePackingOrderRequest request, string currentUser, CancellationToken ct = default);
    Task<PackingOrderDto> ChangeStatusAsync(ulong id, int status, string currentUser, CancellationToken ct = default);
    Task<bool> DeleteAsync(ulong id, CancellationToken ct = default);

    Task<PackingOrderDto> GeneratePackagesAsync(ulong id, string currentUser, CancellationToken ct = default);
    Task<PackingOrderDto> ReallocatePackageQtyAsync(ulong id, ReallocatePackageQtyRequest request, string currentUser, CancellationToken ct = default);
    Task<PackingOrderDto> RecordResultsAsync(ulong id, RecordPackingResultsRequest request, string currentUser, CancellationToken ct = default);
    Task<PackingOrderDto> MarkPackagesPrintedAsync(ulong id, MarkPackagesPrintedRequest request, string currentUser, CancellationToken ct = default);

    Task<PackingOrderPackageDto?> LookupPackageByPayloadAsync(string rawPayload, CancellationToken ct = default);

    Task<PackingWarehouseDocCreatedDto> CreateGoodsIssueAsync(ulong id, CreatePackingGoodsIssueRequest request, string currentUser, CancellationToken ct = default);
    Task<PackingWarehouseDocCreatedDto> CreateGoodsReceiptAsync(ulong id, CreatePackingGoodsReceiptRequest request, string currentUser, CancellationToken ct = default);

    Task<byte[]> ExportExcelAsync(PackingOrderFilterDto? filter = null, CancellationToken ct = default);
}
