using System.Threading;
using System.Threading.Tasks;
using RFactory.Application.Modules.Administration.DTOs;

namespace RFactory.Application.Modules.Administration.Services;

public interface ISystemSettingService
{
    Task<QcWarehouseSettingsDto> GetQcWarehouseSettingsAsync(CancellationToken ct = default);
    Task<QcWarehouseSettingsDto> UpdateQcWarehouseSettingsAsync(UpdateQcWarehouseSettingsRequest request, string currentUser, CancellationToken ct = default);
}
