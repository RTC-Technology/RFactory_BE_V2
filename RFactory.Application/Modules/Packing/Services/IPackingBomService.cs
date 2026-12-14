using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RFactory.Application.Modules.Packing.DTOs;

namespace RFactory.Application.Modules.Packing.Services;

public interface IPackingBomService
{
    Task<List<PackingBomDto>> GetAllAsync(PackingBomFilterDto? filter = null, CancellationToken ct = default);
    Task<PackingBomDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
    Task<PackingBomDto?> GetDefaultForProductAsync(ulong productId, ulong? prePackUnitId = null, CancellationToken ct = default);
    Task<string> GetNextBomCodeAsync(CancellationToken ct = default);
    Task<PackingBomDto> CreateAsync(SavePackingBomRequest request, string currentUser, CancellationToken ct = default);
    Task<PackingBomDto> UpdateAsync(ulong id, SavePackingBomRequest request, string currentUser, CancellationToken ct = default);
    Task<PackingBomDto> CloneAsync(ulong id, string currentUser, CancellationToken ct = default);
    Task<PackingBomDto> ToggleActiveAsync(ulong id, bool isActive, string currentUser, CancellationToken ct = default);
    Task<bool> DeleteAsync(ulong id, CancellationToken ct = default);
    Task<byte[]> ExportExcelAsync(PackingBomFilterDto? filter = null, CancellationToken ct = default);
}
