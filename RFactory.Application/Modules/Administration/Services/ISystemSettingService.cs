using System.Threading;
using System.Threading.Tasks;
using RFactory.Application.Modules.Administration.DTOs;

namespace RFactory.Application.Modules.Administration.Services;

public interface ISystemSettingService
{
    Task<QcWarehouseSettingsDto> GetQcWarehouseSettingsAsync(CancellationToken ct = default);
    Task<QcWarehouseSettingsDto> UpdateQcWarehouseSettingsAsync(UpdateQcWarehouseSettingsRequest request, string currentUser, CancellationToken ct = default);
    Task<PackingSettingsDto> GetPackingSettingsAsync(CancellationToken ct = default);
    Task<PackingSettingsDto> UpdatePackingSettingsAsync(UpdatePackingSettingsRequest request, string currentUser, CancellationToken ct = default);
    Task<PackingBarcodeConfigDto> GetPackingBarcodeConfigAsync(CancellationToken ct = default);
    Task<PackingBarcodeConfigDto> UpdatePackingBarcodeConfigAsync(UpdatePackingBarcodeConfigRequest request, string currentUser, CancellationToken ct = default);
    Task<DisassemblySettingsDto> GetDisassemblySettingsAsync(CancellationToken ct = default);
    Task<DisassemblySettingsDto> UpdateDisassemblySettingsAsync(UpdateDisassemblySettingsRequest request, string currentUser, CancellationToken ct = default);
}
