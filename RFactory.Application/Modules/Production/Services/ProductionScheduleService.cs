using AutoMapper;
using DocumentFormat.OpenXml.Spreadsheet;
using RFactory.Application.Modules.MasterData.DTOs;
using RFactory.Application.Modules.Production.DTOs;
using RFactory.Infrastructure.Entities;
using RFactory.Infrastructure.Persistence;
using RFactory.Shared.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.Production.Services
{
    public class ProductionScheduleService: IProductionScheduleService
    {
        private readonly IRepository<Entities.ProductionSchedule> _repo;
        private readonly IRepository<Entities.ProductionScheduleDetail> _detailRepo;

        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public ProductionScheduleService(
            IRepository<Entities.ProductionSchedule> repo,
            IRepository<Entities.ProductionScheduleDetail> detailRepo,

            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repo = repo;
            _detailRepo = detailRepo;

            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<ProductionScheduleDto>> CreateAsync(ProductionScheduleRequest request, CancellationToken ct = default)
        {
            var existing = await _repo.FirstOrDefault(t => t.Code == request.Code, ct);
            if (existing is not null)
            {
                return Result<ProductionScheduleDto>.Failure($"Production schedule '{request.Code}' already exists.");
            }

            var entity = _mapper.Map<Entities.ProductionSchedule>(request);
            var details = request.ProductionScheduleDetails ?? new List<ProductionScheduleDetailRequest>();

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Add(entity, token);

                // 2. Map + insert Details
                await _detailRepo.AddRange(details.Select(d => ToSDetailEntity(d, entity.Id)).ToList(), token);

                return Result<ProductionScheduleDto>.Success(_mapper.Map<ProductionScheduleDto>(entity));
            }, ct);
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result.Failure($"Production schedule {id} was not found.");
            }

            var details = await _detailRepo.Where(p => p.ProductionScheduleId == id, ct);

            // The lines belong to this receipt and nothing else, so they go with it instead of
            // blocking the delete — deleting is soft on both, and the pair moves together.
            return await _unitOfWork.ExecuteAsync<Result>(async token =>
            {
                await _detailRepo.DeleteRange(details, token);

                await _repo.Delete(entity, token);
                return Result.Success();
            }, ct);
        }

        public async Task<List<ProductionScheduleDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<ProductionScheduleDto>>(await _repo.GetAll(ct));

        public async Task<ProductionScheduleDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionScheduleDto>(entity);
        }

        public async Task<Result<ProductionScheduleDto>> UpdateAsync(ulong id, ProductionScheduleRequest request, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionScheduleDto>.Failure($"Production schedule {id} was not found.");
            }

            var existing = await _repo.FirstOrDefault(t => t.Id != id && t.Code == request.Code, ct);
            if (existing is not null)
            {
                return Result<ProductionScheduleDto>.Failure($"Production schedule {request.Code}' already exists.");
            }

            // Validate shift
            var storeds = await _detailRepo.Where(l => l.ProductionScheduleId == id, ct);
            var details = request.ProductionScheduleDetails;
            var keptShiftIds = (details ?? new List<ProductionScheduleDetailRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            var foreigns = keptShiftIds.Where(lineId => storeds.All(s => s.Id != lineId)).ToList();
            if (foreigns.Count > 0)
            {
                return Result<ProductionScheduleDto>.Failure($"Item(s) {string.Join(", ", foreigns)} do not belong to Production schedule {id}.");
            }

            

            _mapper.Map(request, entity);

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Update(entity, token);

                if (details is not null)
                {
                    await _detailRepo.DeleteRange(storeds.Where(s => !keptShiftIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in details.Where(l => l.Id != 0))
                    {
                        var target = storeds.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _detailRepo.Update(target, token);
                    }

                    await _detailRepo.AddRange(details.Where(l => l.Id == 0).Select(line => ToSDetailEntity(line, id)).ToList(), token);
                }


                return Result<ProductionScheduleDto>.Success(_mapper.Map<ProductionScheduleDto>(entity));
            }, ct);
        }

        private Entities.ProductionScheduleDetail ToSDetailEntity(ProductionScheduleDetailRequest line, ulong id)
        {
            var entity = _mapper.Map<Entities.ProductionScheduleDetail>(line);
            entity.ProductionScheduleId = id;
            return entity;
        }
        
    }

    public class ProductionScheduleDetailService : IProductionScheduleDetailService
    {
        private readonly IRepository<Entities.ProductionScheduleDetail> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public ProductionScheduleDetailService(
            IRepository<Entities.ProductionScheduleDetail> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<ProductionScheduleDetailDto>> CreateAsync(ProductionScheduleDetailRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionScheduleDetail>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionScheduleDetailDto>.Success(_mapper.Map<ProductionScheduleDetailDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production schedule detail {id} was not found.");
        }

        public async Task<List<ProductionScheduleDetailDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionScheduleDetailDto>>(await _repository.GetAll(ct));
        public async Task<ProductionScheduleDetailDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionScheduleDetailDto>(entity);
        }

        public async Task<Result<ProductionScheduleDetailDto>> UpdateAsync(ulong id, ProductionScheduleDetailRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionScheduleDetailDto>.Failure($"Production schedule detail {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionScheduleDetailDto>.Success(_mapper.Map<ProductionScheduleDetailDto>(entity));
        }
    }
}
