using RFactory.Application.Modules.MasterData.DTOs;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.MasterData.Services
{
    public interface IUnitConversionPartnerService
    {
        Task<List<UnitConversionPartnerDto>> GetAllAsync(CancellationToken ct = default);
        Task<UnitConversionPartnerDto?> GetByIdAsync(ulong id, CancellationToken ct = default);
        Task<Result<UnitConversionPartnerDto>> CreateAsync(UnitConversionPartnerRequest request, CancellationToken ct = default);
        Task<Result<UnitConversionPartnerDto>> UpdateAsync(ulong id, UnitConversionPartnerRequest request, CancellationToken ct = default);
        Task<Result> DeleteAsync(ulong id, CancellationToken ct = default);
    }
}
