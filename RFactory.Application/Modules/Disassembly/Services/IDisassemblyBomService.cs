using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RFactory.Application.Modules.Disassembly.DTOs;

namespace RFactory.Application.Modules.Disassembly.Services;

public interface IDisassemblyBomService
{
    Task<List<DisassemblyBomDto>> GetAllAsync(DisassemblyBomFilterDto? filter = null, CancellationToken ct = default);
    Task<List<DisassemblyBomDto>> GetByRecoveredProductAsync(ulong recoveredProductId, CancellationToken ct = default);
    Task<DisassemblyBomDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
    Task<string> GetNextBomCodeAsync(CancellationToken ct = default);
    Task<DisassemblyBomDto> CreateAsync(SaveDisassemblyBomRequest request, string currentUser, CancellationToken ct = default);
    Task<DisassemblyBomDto> UpdateAsync(ulong id, SaveDisassemblyBomRequest request, string currentUser, CancellationToken ct = default);
    Task<DisassemblyBomDto> CloneAsync(ulong id, string currentUser, CancellationToken ct = default);
    Task<DisassemblyBomDto> ToggleActiveAsync(ulong id, bool isActive, string currentUser, CancellationToken ct = default);
    Task<bool> DeleteAsync(ulong id, CancellationToken ct = default);
    Task<byte[]> ExportExcelAsync(DisassemblyBomFilterDto? filter = null, CancellationToken ct = default);
}
