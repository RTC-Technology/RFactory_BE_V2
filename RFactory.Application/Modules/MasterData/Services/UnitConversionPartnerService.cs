using AutoMapper;
using DocumentFormat.OpenXml.Spreadsheet;
using RFactory.Application.Modules.MasterData.DTOs;
using RFactory.Infrastructure.Persistence;
using RFactory.Shared.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.MasterData.Services
{
    public class UnitConversionPartnerService: IUnitConversionPartnerService
    {
        private readonly IRepository<Entities.UnitConversionPartner> _repository;
        private readonly IMapper _mapper;

        public UnitConversionPartnerService(
            IRepository<Entities.UnitConversionPartner> repository,
            IMapper mapper)
        {
            _repository = repository;
            _mapper = mapper;
        }

        public async Task<Result<UnitConversionPartnerDto>> CreateAsync(UnitConversionPartnerRequest request, CancellationToken ct = default)
        {
            var existing = await _repository.FirstOrDefault(p => p.PartnerType == request.PartnerType
                                                                && p.FromUnitId == request.FromUnitId
                                                                && p.ToUnitId == request.ToUnitId, ct);
            if (existing is not null)
            {
                return Result<UnitConversionPartnerDto>.Failure($"Unit Conversion Partner '{request.PartnerType}' already exists.");
            }

            var entity = _mapper.Map<Entities.UnitConversionPartner>(request);
            await _repository.Add(entity, ct);
            return Result<UnitConversionPartnerDto>.Success(_mapper.Map<UnitConversionPartnerDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Unit Conversion Partner {id} was not found.");
        }

        public async Task<List<UnitConversionPartnerDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<UnitConversionPartnerDto>>(await _repository.GetAll(ct));
        public async Task<UnitConversionPartnerDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<UnitConversionPartnerDto>(entity);
        }

        public async Task<Result<UnitConversionPartnerDto>> UpdateAsync(ulong id, UnitConversionPartnerRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<UnitConversionPartnerDto>.Failure($"Unit Conversion Partner {id} was not found.");
            }

            var existing = await _repository.FirstOrDefault(p => p.Id != id && p.PartnerType == request.PartnerType
                                                                            && p.FromUnitId == request.FromUnitId
                                                                            && p.ToUnitId == request.ToUnitId, ct);
            if (existing is not null)
            {
                return Result<UnitConversionPartnerDto>.Failure($"Unit Conversion Partner '{request.PartnerType}' already exists.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<UnitConversionPartnerDto>.Success(_mapper.Map<UnitConversionPartnerDto>(entity));
        }
    }
}
