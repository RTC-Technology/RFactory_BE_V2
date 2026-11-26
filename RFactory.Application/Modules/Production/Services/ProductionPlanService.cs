using AutoMapper;
using RFactory.Application.Modules.Production.DTOs;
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
    public class ProductionPlanService : IProductionPlanService
    {
        private readonly IRepository<Entities.ProductionPlan> _repo;
        private readonly IRepository<Entities.ProductionPlanDetail> _detailRepo;
        private readonly IRepository<Entities.ProductionPlanDemand> _demandRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public ProductionPlanService(
            IRepository<Entities.ProductionPlan> repo,
            IRepository<Entities.ProductionPlanDetail> detailRepo,
            IRepository<Entities.ProductionPlanDemand> demandRepo,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repo = repo;
            _detailRepo = detailRepo;
            _demandRepo = demandRepo;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<ProductionPlanDto>> CreateAsync(ProductionPlanRequest request, CancellationToken ct = default)
        {
            var existing = await _repo.FirstOrDefault(t => t.PlanNo == request.PlanNo, ct);
            if (existing is not null)
            {
                return Result<ProductionPlanDto>.Failure($"Production plan '{request.PlanNo}' already exists.");
            }

            var entity = _mapper.Map<Entities.ProductionPlan>(request);
            var details = request.ProductionPlanDetails ?? new List<ProductionPlanDetailRequest>();
            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Add(entity, token);

                // 2. Map + insert Details
                //await _detailRepo.AddRange(items.Select(item => ToItemEntity(item, entity.Id)).ToList(), token);
                foreach (var detail in details)
                {
                    var detailEntity = ToDetailEntity(detail, entity.Id);
                    await _detailRepo.Add(detailEntity, token);

                    var demands = detail.ProductionPlanDemands ?? new List<ProductionPlanDemandRequest>();

                    await _demandRepo.AddRange(demands.Select(item => ToDemandEntity(item, detailEntity.Id)).ToList(), token);
                }

                return Result<ProductionPlanDto>.Success(_mapper.Map<ProductionPlanDto>(entity));
            }, ct);
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result.Failure($"Production plan {id} was not found.");
            }

            //var receiptId = (long)id;
            var details = await _detailRepo.Where(p => p.ProductionPlanId == id, ct);
            var demands = await _demandRepo.Where(x => details.Select(t => t.Id).Contains(x.ProductionPlanDetailId), ct);

            // The lines belong to this receipt and nothing else, so they go with it instead of
            // blocking the delete — deleting is soft on both, and the pair moves together.
            return await _unitOfWork.ExecuteAsync<Result>(async token =>
            {
                await _demandRepo.DeleteRange(demands, token);
                await _detailRepo.DeleteRange(details, token);

                await _repo.Delete(entity, token);
                return Result.Success();
            }, ct);
        }

        public async Task<List<ProductionPlanDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<ProductionPlanDto>>(await _repo.GetAll(ct));

        public async Task<ProductionPlanDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionPlanDto>(entity);
        }

        public async Task<Result<ProductionPlanDto>> UpdateAsync(ulong id, ProductionPlanRequest request, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionPlanDto>.Failure($"Production plan {id} was not found.");
            }

            var existing = await _repo.FirstOrDefault(t => t.Id != id && t.PlanNo == request.PlanNo, ct);
            if (existing is not null)
            {
                return Result<ProductionPlanDto>.Failure($"Production plan '{request.PlanNo}' already exists.");
            }

            var items = request.ProductionPlanDetails;

            // Kiểm tra trùng ProductId trong payload (vì map detail theo ProductId)
            if (items is not null)
            {
                var duplicateProductIds = items
                    .GroupBy(l => l.ProductId)
                    .Where(g => g.Count() > 1)
                    .Select(g => g.Key)
                    .ToList();

                if (duplicateProductIds.Count > 0)
                {
                    return Result<ProductionPlanDto>.Failure($"Duplicate ProductId(s) in production plan details: {string.Join(", ", duplicateProductIds)}.");
                }
            }

            var storedItems = await _detailRepo.Where(l => l.ProductionPlanId == id, ct);

            var storedDetailIds = storedItems.Select(s => s.Id).ToList();
            var storedDemands = storedDetailIds.Count > 0
                ? await _demandRepo.Where(d => storedDetailIds.Contains(d.ProductionPlanDetailId), ct)
                : new List<Entities.ProductionPlanDemand>();

            _mapper.Map(request, entity);

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Update(entity, token);

                // A null list means the caller is editing the header only; an empty one means
                // the plan really has no lines left.
                if (items is not null)
                {
                    var requestProductIds = items.Select(l => l.ProductId).ToHashSet();

                    // 1. Xóa các detail không còn trong request (so theo ProductId) kèm demands con
                    var removedDetails = storedItems.Where(s => !requestProductIds.Contains(s.ProductId)).ToList();
                    if (removedDetails.Count > 0)
                    {
                        var removedDetailIds = removedDetails.Select(s => s.Id).ToHashSet();
                        var demandsOfRemovedDetails = storedDemands
                            .Where(d => removedDetailIds.Contains(d.ProductionPlanDetailId))
                            .ToList();

                        if (demandsOfRemovedDetails.Count > 0)
                        {
                            await _demandRepo.DeleteRange(demandsOfRemovedDetails, token);
                        }

                        await _detailRepo.DeleteRange(removedDetails, token);
                    }

                    // 2. Map detail theo ProductId (update nếu đã có, thêm mới nếu chưa có) & sync demands
                    var storedByProductId = storedItems
                        .GroupBy(s => s.ProductId)
                        .ToDictionary(g => g.Key, g => g.First());

                    foreach (var line in items)
                    {
                        ulong detailId;

                        if (storedByProductId.TryGetValue(line.ProductId, out var target))
                        {
                            detailId = target.Id;
                            _mapper.Map(line, target);
                            target.Id = detailId;
                            target.ProductionPlanId = entity.Id;
                            await _detailRepo.Update(target, token);
                        }
                        else
                        {
                            var detailEntity = ToDetailEntity(line, entity.Id);
                            await _detailRepo.Add(detailEntity, token);
                            detailId = detailEntity.Id;
                        }

                        // 3. Sync demands của detail hiện tại (bỏ qua ProductionPlanDetailId từ request)
                        var demands = line.ProductionPlanDemands;
                        if (demands is not null)
                        {
                            var storedDemandsForLine = storedDemands
                                .Where(d => d.ProductionPlanDetailId == detailId)
                                .ToList();

                            var keptDemandIds = demands
                                .Where(d => d.Id != 0)
                                .Select(d => d.Id)
                                .ToHashSet();

                            var demandsToDelete = storedDemandsForLine
                                .Where(s => !keptDemandIds.Contains(s.Id))
                                .ToList();

                            if (demandsToDelete.Count > 0)
                            {
                                await _demandRepo.DeleteRange(demandsToDelete, token);
                            }

                            var storedDemandById = storedDemandsForLine.ToDictionary(s => s.Id);
                            var newDemands = new List<Entities.ProductionPlanDemand>();

                            foreach (var demand in demands)
                            {
                                if (demand.Id != 0 && storedDemandById.TryGetValue(demand.Id, out var targetDemand))
                                {
                                    var demandId = targetDemand.Id;
                                    _mapper.Map(demand, targetDemand);
                                    targetDemand.Id = demandId;
                                    targetDemand.ProductionPlanDetailId = detailId;
                                    targetDemand.ProductId = (long)line.ProductId;
                                    await _demandRepo.Update(targetDemand, token);
                                }
                                else
                                {
                                    var demandEntity = ToDemandEntity(demand, detailId);
                                    demandEntity.ProductionPlanDetailId = detailId;
                                    demandEntity.ProductId = (long)line.ProductId;
                                    newDemands.Add(demandEntity);
                                }
                            }

                            if (newDemands.Count > 0)
                            {
                                await _demandRepo.AddRange(newDemands, token);
                            }
                        }
                    }
                }

                return Result<ProductionPlanDto>.Success(_mapper.Map<ProductionPlanDto>(entity));
            }, ct);
        }

        private Entities.ProductionPlanDetail ToDetailEntity(ProductionPlanDetailRequest line, ulong id)
        {
            var entity = _mapper.Map<Entities.ProductionPlanDetail>(line);
            entity.ProductionPlanId = id;
            return entity;
        }
        private Entities.ProductionPlanDemand ToDemandEntity(ProductionPlanDemandRequest line, ulong id)
        {
            var entity = _mapper.Map<Entities.ProductionPlanDemand>(line);
            entity.ProductionPlanDetailId = id;
            return entity;
        }
    }

    public class ProductionPlanDetailService : IProductionPlanDetailService
    {
        private readonly IRepository<Entities.ProductionPlanDetail> _repository;
        private readonly IMapper _mapper;

        public ProductionPlanDetailService(
            IRepository<Entities.ProductionPlanDetail> repository,
            IMapper mapper)
        {
            _repository = repository;
            _mapper = mapper;
        }

        public async Task<Result<ProductionPlanDetailDto>> CreateAsync(ProductionPlanDetailRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionPlanDetail>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionPlanDetailDto>.Success(_mapper.Map<ProductionPlanDetailDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production plan detail {id} was not found.");
        }

        public async Task<List<ProductionPlanDetailDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionPlanDetailDto>>(await _repository.GetAll(ct));
        public async Task<ProductionPlanDetailDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionPlanDetailDto>(entity);
        }

        public async Task<Result<ProductionPlanDetailDto>> UpdateAsync(ulong id, ProductionPlanDetailRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionPlanDetailDto>.Failure($"Production plan detail {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionPlanDetailDto>.Success(_mapper.Map<ProductionPlanDetailDto>(entity));
        }
    }

    public class ProductionPlanDemandService : IProductionPlanDemandService
    {
        private readonly IRepository<Entities.ProductionPlanDemand> _repository;
        private readonly IMapper _mapper;

        public ProductionPlanDemandService(
            IRepository<Entities.ProductionPlanDemand> repository,
            IMapper mapper)
        {
            _repository = repository;
            _mapper = mapper;
        }

        public async Task<Result<ProductionPlanDemandDto>> CreateAsync(ProductionPlanDemandRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionPlanDemand>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionPlanDemandDto>.Success(_mapper.Map<ProductionPlanDemandDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production plan demand {id} was not found.");
        }

        public async Task<List<ProductionPlanDemandDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionPlanDemandDto>>(await _repository.GetAll(ct));

        public async Task<ProductionPlanDemandDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionPlanDemandDto>(entity);
        }

        public async Task<Result<ProductionPlanDemandDto>> UpdateAsync(ulong id, ProductionPlanDemandRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionPlanDemandDto>.Failure($"Production plan demand {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionPlanDemandDto>.Success(_mapper.Map<ProductionPlanDemandDto>(entity));
        }
    }
}
