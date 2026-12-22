using AutoMapper;
using DocumentFormat.OpenXml.Spreadsheet;
using RFactory.Application.Modules.MasterData.DTOs;
using RFactory.Infrastructure.Entities;
using RFactory.Infrastructure.Persistence;
using RFactory.Shared.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RFactory.Application.Modules.MasterData.Services
{
    public class SupplierService:ISupplierService
    {
        private readonly IRepository<Supplier> _repository;
        private readonly IRepository<UnitConversionPartner> _unitConversionPartnerRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public SupplierService(IRepository<Supplier> repository, IRepository<UnitConversionPartner> unitConversionPartnerRepo, IUnitOfWork unitOfWork, IMapper mapper)
        {
            _repository = repository;
            _unitConversionPartnerRepo = unitConversionPartnerRepo; 
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<List<SupplierDto>> GetAllAsync(CancellationToken ct = default)
        {
            var areas = await _repository.GetAll(ct);
            return _mapper.Map<List<SupplierDto>>(areas);
        }

        public async Task<SupplierDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var area = await _repository.GetById(id, ct);
            return area is null ? null : _mapper.Map<SupplierDto>(area);
        }

        public async Task<Result<SupplierDto>> CreateAsync(CreateSupplierRequest request, CancellationToken ct = default)
        {
            var existing = await _repository.FirstOrDefault(t => t.SupplierCode == request.SupplierCode, ct);
            if (existing is not null)
            {
                return Result<SupplierDto>.Failure($"Supplier '{request.SupplierCode}' already exists.");
            }

            var entity = _mapper.Map<Supplier>(request);
            var unitConversionPartners = request.UnitConversionPartners ?? new List<UnitConversionPartnerRequest>();
            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repository.Add(entity, token);

                // 2. Map + insert Details
                await _unitConversionPartnerRepo.AddRange(
                    unitConversionPartners.Select(partner => ToUnitConversionPartnerEntity(partner, entity.Id)).ToList(), token);

                return Result<SupplierDto>.Success(_mapper.Map<SupplierDto>(entity));
            }, ct);
        }

        public async Task<Result<SupplierDto>> UpdateAsync(ulong id, UpdateSupplierRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<SupplierDto>.Failure($"Supplier {id} was not found.");
            }

            var existing = await _repository.FirstOrDefault(t => t.Id != id && t.SupplierCode == request.SupplierCode, ct);
            if (existing is not null)
            {
                return Result<SupplierDto>.Failure($"Supplier '{request.SupplierCode}' already exists.");
            }


            var storedUnits = await _unitConversionPartnerRepo.Where(l => l.PartnerId == id && l.PartnerType == (int)PARTNER_TYPE.SUPPLIER, ct);
            var unitConversionPartners = request.UnitConversionPartners;
            var keptUnitIds = (unitConversionPartners ?? new List<UnitConversionPartnerRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            // The list replaces the whole set, so an id from another receipt would be edited
            // here and dropped from where it belongs. Reject the payload instead.
            var foreignUnits = keptUnitIds.Where(lineId => storedUnits.All(s => s.Id != lineId)).ToList();
            if (foreignUnits.Count > 0)
            {
                return Result<SupplierDto>.Failure($"UnitConversionPartner(s) {string.Join(", ", foreignUnits)} do not belong to Supplier {id}.");
            }


            _mapper.Map(request, entity);

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repository.Update(entity, token);

                // A null list means the caller is editing the header only; an empty one means
                // the receipt really has no lines left.
                

                if (unitConversionPartners is not null)
                {
                    await _unitConversionPartnerRepo.DeleteRange(storedUnits.Where(s => !keptUnitIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in unitConversionPartners.Where(l => l.Id != 0))
                    {
                        var target = storedUnits.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _unitConversionPartnerRepo.Update(target, token);
                    }

                    await _unitConversionPartnerRepo.AddRange(unitConversionPartners.Where(l => l.Id == 0).Select(line => ToUnitConversionPartnerEntity(line, id)).ToList(), token);
                }

                return Result<SupplierDto>.Success(_mapper.Map<SupplierDto>(entity));
            }, ct);
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result.Failure($"Supplier {id} was not found.");
            }

            //var receiptId = (long)id;
            var unitConversionPartners = await _unitConversionPartnerRepo.Where(p => p.PartnerId == id && p.PartnerType == (int)PARTNER_TYPE.CUSTOMER, ct);
            // The lines belong to this receipt and nothing else, so they go with it instead of
            // blocking the delete — deleting is soft on both, and the pair moves together.
            return await _unitOfWork.ExecuteAsync<Result>(async token =>
            {
                await _unitConversionPartnerRepo.DeleteRange(unitConversionPartners, token);

                await _repository.Delete(entity, token);
                return Result.Success();
            }, ct);
        }

        private UnitConversionPartner ToUnitConversionPartnerEntity(UnitConversionPartnerRequest line, ulong id)
        {
            var entity = _mapper.Map<UnitConversionPartner>(line);
            entity.PartnerId = id;
            entity.PartnerType = (int)PARTNER_TYPE.SUPPLIER;
            return entity;
        }
    }
}
