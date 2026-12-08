using AutoMapper;
using RFactory.Application.Modules.Inventory.DTOs;
using RFactory.Application.Modules.Inventory.Services;
using RFactory.Application.Modules.Production.DTOs;
using RFactory.Infrastructure.Dapper;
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

    public class ProductionPlanCalculationService : IProductionPlanCalculationService
    {
        private readonly IRepository<Entities.ProductionPlan> _planRepository;
        private readonly IRepository<Entities.ProductionPlanCalculation> _repository;
        private readonly IRepository<Entities.ProductionPlanDetail> _detailRepository;

        private readonly IProductionPlanFgBalanceService _fgService;
        private readonly IProductionPlanMaterialService _materialService;
        private readonly IProductionPlanMaterialBalanceService _materialBalanceService;

        private readonly IMapper _mapper;
        public ProductionPlanCalculationService(
            IRepository<Entities.ProductionPlan> planRepository,
            IRepository<Entities.ProductionPlanCalculation> repository,
            IRepository<Entities.ProductionPlanDetail> detailRepository,
            IProductionPlanFgBalanceService fgService,
            IProductionPlanMaterialService materialService,
            IProductionPlanMaterialBalanceService materialBalanceService,
            IMapper mapper)
        {
            _planRepository = planRepository;
            _repository = repository;
            _detailRepository = detailRepository;
            _fgService = fgService;
            _materialService = materialService;
            _materialBalanceService = materialBalanceService;
            _mapper = mapper;
        }

        public async Task<Result<ProductionPlanCalculationDto>> CreateAsync(ProductionPlanCalculationRequest request, CancellationToken ct = default)
        {
            //var entity = _mapper.Map<Entities.ProductionPlanCalculation>(request);
            //await _repository.Add(entity, ct);
            //return Result<ProductionPlanCalculationDto>.Success(_mapper.Map<ProductionPlanCalculationDto>(entity));

            ulong productionPlanId = request.ProductionPlanId;
            var plan = await _planRepository.GetById(productionPlanId, ct);

            if (plan is null || plan.IsDeleted)
            {
                return Result<ProductionPlanCalculationDto>.Failure($"Production plan {productionPlanId} was not found.");
            }

            var calculations = await _repository.GetAll(ct);

            var previousCalculation = calculations
                .Where(x => x.ProductionPlanId == productionPlanId && !x.IsDeleted)
                .OrderByDescending(x => x.CalculationDate)
                .FirstOrDefault();

            var calculation = new Entities.ProductionPlanCalculation
            {
                ProductionPlanId = productionPlanId,
                CalculationNo = (await GenerateCalculationNosAsync(new List<ulong> { productionPlanId }, ct))[productionPlanId],
                CalculationDate = DateTime.Now,
                Status = (int)CalculationStatus.Processing,
                CalculationGroupId = await GenerateCalculationGroupAsync(ct)
            };

            await _repository.Add(calculation, ct);



            return Result<ProductionPlanCalculationDto>.Success(_mapper.Map<ProductionPlanCalculationDto>(calculation));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production plan calculation {id} was not found.");
        }
        public async Task<List<ProductionPlanCalculationDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionPlanCalculationDto>>(await _repository.GetAll(ct));
        public async Task<ProductionPlanCalculationDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionPlanCalculationDto>(entity);
        }
        public async Task<Result<ProductionPlanCalculationDto>> UpdateAsync(ulong id, ProductionPlanCalculationRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionPlanCalculationDto>.Failure($"Production plan calculation {id} was not found.");
            }
            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionPlanCalculationDto>.Success(_mapper.Map<ProductionPlanCalculationDto>(entity));
        }

        public async Task<Result> CompleteCalculationAsync(ProductionPlanCalculation calculation, CancellationToken ct = default)
        {
            //var calEntity = await _repository.GetById(calculation.Id, ct);

            if (calculation is null) return Result.Failure($"Production plan calculation {calculation?.Id} was not found.");

            calculation.Status = (int)CalculationStatus.Completed;
            await _repository.Update(calculation, ct);

            return Result.Success();
        }


        public async Task<Result> FailCalculationAsync(ProductionPlanCalculation calculation, string errorMessage, CancellationToken ct = default)
        {
            //var calEntity = await _repository.GetById(calculation.Id, ct);

            if (calculation is null) return Result.Failure($"Production plan calculation {calculation?.Id} was not found.");

            calculation.Status = (int)CalculationStatus.Failed;
            calculation.Remark = errorMessage;

            await _repository.Update(calculation, ct);

            return Result.Success();
        }

        public async Task<Result<ProductionPlanCalculationDto>> CalculateAsync(ProductionPlanCalculationRequest cal, CancellationToken ct = default)
        {
            // BƯỚC 1: Tạo phiên tính toán
            var sessionResult = await CreateAsync(cal, ct);

            if (!sessionResult.Succeeded) return Result<ProductionPlanCalculationDto>.Failure(sessionResult.Error);

            var calculation = sessionResult.Data;
            if (calculation is null) return Result<ProductionPlanCalculationDto>.Failure("Failed to create calculation session.");
            var calEntity = await _repository.GetById(calculation.Id, ct);
            try
            {
                var productionPlanId = cal.ProductionPlanId;
                // BƯỚC 2: Lấy kế hoạch
                var plan = await _planRepository.GetById(productionPlanId, ct);

                if (plan is null) throw new Exception("Production plan does not exist.");

                // BƯỚC 3: Lấy danh sách detail
                var details = (await _detailRepository.GetAll(ct))
                    .Where(x => x.ProductionPlanId == productionPlanId)
                    .ToList();

                if (details.Count == 0) throw new Exception("Production plan has no details.");

                // BƯỚC 4: Kiểm tra tồn kho và phân bổ
                var fgResult = await _fgService.CalculateAsync(plan, calculation.Id, details, ct);

                if (!fgResult.Succeeded) throw new Exception(fgResult.Error);

                // BƯỚC 5: Cập nhật detail
                //foreach (var detail in details)
                //{
                //    await _detailRepository.Update(detail, ct);
                //}

                // BƯỚC 6: Hoàn thành phiên

                var completeResult = await CompleteCalculationAsync(calEntity, ct);

                if (!completeResult.Succeeded) throw new Exception(completeResult.Error);

                return Result<ProductionPlanCalculationDto>.Success(
                    calculation is not null
                        ? new ProductionPlanCalculationDto
                        {
                            Id = calculation.Id,
                            ProductionPlanId = calculation.ProductionPlanId,
                            CalculationNo = calculation.CalculationNo,
                            Status = calculation.Status,
                            CalculationDate = calculation.CalculationDate,
                            //CompletedDate = calculation.CompletedDate
                        }
                        : null!);
            }
            catch (Exception ex)
            {
                await FailCalculationAsync(calEntity, ex.Message, ct);

                return Result<ProductionPlanCalculationDto>.Failure(ex.Message);
            }
        }

        public async Task<Result> SupersedeCalculationAsync(ProductionPlanCalculation calculation, string errorMessage, CancellationToken ct = default)
        {
            var calEntity = await _repository.GetById(calculation.Id, ct);
            if (calEntity is null) return Result.Failure($"Production plan calculation {calculation.Id} was not found.");

            calEntity.Status = (int)CalculationStatus.Superseded;

            await _repository.Update(calEntity, ct);

            return Result.Success();
        }

        //public async Task<Result<List<ProductionPlanCalculationDto>>> CalculateBatchAsync(List<ProductionPlanCalculationRequest> cals, CancellationToken ct = default)
        //{
        //    var productionPlanIds = cals.Select(x => x.ProductionPlanId).ToList();

        //    if (productionPlanIds == null || productionPlanIds.Count == 0)
        //    {
        //        return Result<List<ProductionPlanCalculationDto>>.Failure("No production plans selected.");
        //    }

        //    var ids = productionPlanIds.Distinct().ToList();
        //    var items = new List<ProductionPlanCalculationItem>();
        //    try
        //    {
        //        // BƯỚC 1: Lấy danh sách kế hoạch được chọn
        //        var plans = _mapper.Map<List<ProductionPlanDto>>(await _planRepository.Where((x => ids.Contains(x.Id) && !x.IsDeleted), ct));

        //        if (plans.Count != ids.Count)
        //        {
        //            return Result<List<ProductionPlanCalculationDto>>.Failure("Some production plans were not found.");
        //        }

        //        // BƯỚC 2: Sắp xếp Priority trước, PlanDate sau
        //        plans = plans
        //            .OrderBy(x => x.Priority ?? int.MaxValue)
        //            .ThenBy(x => x.PlanDate)
        //            .ThenBy(x => x.Id)
        //            .ToList();

        //        // BƯỚC 3: Lấy detail của các kế hoạch
        //        var allDetails = _mapper.Map<List<ProductionPlanDetailDto>>(
        //            await _detailRepository.Where((x => ids.Contains(x.ProductionPlanId) && !x.IsDeleted), ct));

        //        foreach (var plan in plans)
        //        {
        //            var details = allDetails.Where(x => x.ProductionPlanId == plan.Id).ToList();

        //            if (details.Count == 0)
        //            {
        //                return Result<List<ProductionPlanCalculationDto>>.Failure($"Production plan {plan.PlanNo} has no details.");
        //            }

        //            // BƯỚC 4: Tạo calculation session riêng cho từng kế hoạch
        //            var previousCalculation = (await _repository.Where(x => x.ProductionPlanId == plan.Id
        //            && x.Status == (int)CalculationStatus.Completed
        //            && !x.IsDeleted, ct))
        //                .OrderByDescending(x => x.CalculationDate)
        //                .ThenByDescending(x => x.Id)
        //                .FirstOrDefault();

        //            var calculation = new Entities.ProductionPlanCalculation
        //            {
        //                ProductionPlanId = plan.Id,
        //                CalculationNo = await GenerateCalculationNoAsync(plan.Id, ct),
        //                CalculationDate = DateTime.Now,
        //                Status = (int)CalculationStatus.Processing
        //            };

        //            await _repository.Add(calculation, ct);

        //            items.Add(new ProductionPlanCalculationItem
        //            {
        //                Plan = plan,
        //                Calculation = _mapper.Map<ProductionPlanCalculationDto>(calculation),
        //                Details = details
        //            });
        //        }

        //        // BƯỚC 5: Lấy toàn bộ ProductId không trùng
        //        var productIds = allDetails
        //            .Select(x => checked((ulong)x.ProductId))
        //            .Distinct()
        //            .ToList();

        //        // Các kế hoạch trong cùng batch phải thuộc cùng Factory
        //        var factoryIds = plans
        //            .Select(x => x.FactoryId)
        //            .Distinct()
        //            .ToList();

        //        if (factoryIds.Count != 1 || factoryIds[0] == null)
        //        {
        //            throw new Exception("Selected production plans must belong to the same factory.");
        //        }

        //        // BƯỚC 6: Lấy tồn kho một lần
        //        var inventoryResult = await _fgService.GetFinishedGoodsBalanceAsync(factoryIds[0]!.Value, productIds, ct);

        //        if (!inventoryResult.Succeeded) throw new Exception(inventoryResult.Error);

        //        // BƯỚC 7: Phân bổ tồn kho cho toàn bộ kế hoạch
        //        var fgResult = await _fgService.CalculateBatchAsync(items, inventoryResult.Data, ct);

        //        if (!fgResult.Succeeded) throw new Exception(fgResult.Error);

        //        // BƯỚC 8: Hoàn thành calculation và cập nhật kế hoạch
        //        var calculations = await _repository.GetAll(ct);

        //        foreach (var item in items)
        //        {
        //            // Chuyển calculation Completed cũ thành Superseded
        //            var previousCalculation = calculations
        //                .Where(x =>
        //                    x.ProductionPlanId == item.Plan.Id &&
        //                    x.Id != item.Calculation.Id &&
        //                    x.Status == (int)CalculationStatus.Completed)
        //                .OrderByDescending(x => x.CalculationDate)
        //                .ThenByDescending(x => x.Id)
        //                .FirstOrDefault();

        //            if (previousCalculation != null)
        //            {
        //                previousCalculation.Status = (int)CalculationStatus.Superseded;
        //                previousCalculation.UpdatedDate = DateTime.Now;

        //                await _repository.Update(previousCalculation, ct);
        //            }

        //            item.Calculation.Status = (int)CalculationStatus.Completed;
        //            item.Calculation.InventorySnapshotDate = DateTime.Now;

        //            var calEntity = await _repository.GetById(item.Calculation.Id, ct); ;
        //            if (calEntity is not null) await _repository.Update(_mapper.Map(item.Calculation, calEntity), ct);


        //            item.Plan.Status = (int)ProductionPlanStatus.Calculated;

        //            var planEntity = await _planRepository.GetById(item.Plan.Id, ct); ;
        //            if (planEntity is not null) await _planRepository.Update(_mapper.Map(item.Plan, planEntity), ct);
        //            //await _planRepository.Update(_mapper.Map(item.Plan, planEntity), ct);
        //        }

        //        return Result<List<ProductionPlanCalculationDto>>.Success(_mapper.Map<List<ProductionPlanCalculationDto>>(items.Select(x => x.Calculation).ToList()));
        //    }
        //    catch (Exception ex)
        //    {
        //        foreach (var item in items)
        //        {
        //            if (item.Calculation.Status == (int)CalculationStatus.Processing)
        //            {
        //                item.Calculation.Status = (int)CalculationStatus.Failed;
        //                item.Calculation.Remark = ex.Message;

        //                var calEntity = await _repository.GetById(item.Calculation.Id, ct); ;
        //                if (calEntity is not null) await _repository.Update(_mapper.Map(item.Calculation, calEntity), ct);

        //                //await _repository.Update(item.Calculation, ct);
        //            }
        //        }

        //        return Result<List<ProductionPlanCalculationDto>>.Failure(ex.Message);
        //    }
        //}

        public async Task<Result<List<ProductionPlanCalculationDto>>> CalculateBatchAsync(List<ProductionPlanCalculationRequest> cals, CancellationToken ct = default)
        {
            if (cals == null || cals.Count == 0)
            {
                return Result<List<ProductionPlanCalculationDto>>.Failure("No production plans selected.");
            }

            var planIds = cals.Select(x => x.ProductionPlanId).Distinct().ToList();
            var items = new List<ProductionPlanCalculationItem>();
            var trackedEntries = new List<(
                Entities.ProductionPlan PlanEntity,
                Entities.ProductionPlanCalculation CalEntity,
                ProductionPlanCalculationItem Item)>();

            try
            {
                // BƯỚC 1: Lấy danh sách kế hoạch được chọn
                var planEntities = await _planRepository.Where(x => planIds.Contains(x.Id) && !x.IsDeleted, ct);

                if (planEntities.Count != planIds.Count) return Result<List<ProductionPlanCalculationDto>>.Failure("Some production plans were not found.");


                // BƯỚC 2: Sắp xếp Priority trước, PlanDate sau
                planEntities = planEntities
                    .OrderBy(x => x.Priority ?? int.MaxValue)
                    .ThenBy(x => x.PlanDate)
                    .ThenBy(x => x.Id)
                    .ToList();

                // Fail-fast: Các kế hoạch trong cùng batch phải thuộc cùng Factory
                var factoryIds = planEntities
                    .Select(x => x.FactoryId)
                    .Distinct()
                    .ToList();

                //if (factoryIds.Count != 1 || factoryIds[0] == null)
                //{
                //    return Result<List<ProductionPlanCalculationDto>>.Failure("Selected production plans must belong to the same factory.");
                //}

                // BƯỚC 3: Lấy detail của các kế hoạch và nhóm theo ProductionPlanId
                var allDetails = _mapper.Map<List<ProductionPlanDetailDto>>(await _detailRepository.Where(x => planIds.Contains(x.ProductionPlanId) && !x.IsDeleted, ct));

                var detailsByPlanId = allDetails.ToLookup(x => x.ProductionPlanId);

                // Fail-fast: Đảm bảo tất cả plan đều có detail trước khi ghi DB
                foreach (var planEntity in planEntities)
                {
                    if (!detailsByPlanId[planEntity.Id].Any())
                    {
                        return Result<List<ProductionPlanCalculationDto>>.Failure($"Production plan {planEntity.PlanNo} has no details.");
                    }
                }

                // BƯỚC 4: Tạo calculation session riêng cho từng kế hoạch
                var now = DateTime.Now;

                var calculationNos = await GenerateCalculationNosAsync(planIds, ct);

                var calculationGroupId = await GenerateCalculationGroupAsync(ct);
                foreach (var planEntity in planEntities)
                {
                    var calculation = new Entities.ProductionPlanCalculation
                    {
                        ProductionPlanId = planEntity.Id,
                        CalculationNo = calculationNos[planEntity.Id],
                        CalculationDate = now,
                        Status = (int)CalculationStatus.Processing,
                        CalculationGroupId = calculationGroupId
                    };

                    await _repository.Add(calculation, ct);

                    var item = new ProductionPlanCalculationItem
                    {
                        Plan = _mapper.Map<ProductionPlanDto>(planEntity),
                        Calculation = _mapper.Map<ProductionPlanCalculationDto>(calculation),
                        Details = detailsByPlanId[planEntity.Id].ToList()
                    };

                    items.Add(item);
                    trackedEntries.Add((planEntity, calculation, item));
                }

                // BƯỚC 5: Lấy toàn bộ ProductId không trùng
                var productIds = allDetails
                    .Select(x => checked((ulong)x.ProductId))
                    .Distinct()
                    .ToList();

                // BƯỚC 6: Lấy tồn kho một lần
                var inventoryResult = await _fgService.GetFinishedGoodsBalanceAsync(factoryIds[0]!.Value, productIds, ct);

                if (!inventoryResult.Succeeded) throw new Exception(inventoryResult.Error);


                // BƯỚC 7: Phân bổ tồn kho cho toàn bộ kế hoạch
                var fgResult = await _fgService.CalculateBatchAsync(items, inventoryResult.Data, ct);

                if (!fgResult.Succeeded) throw new Exception(fgResult.Error);

                // =====================================================
                // BƯỚC 9: BUNG BOM VÀ CHUẨN BỊ NHU CẦU VẬT TƯ
                // =====================================================

                var materialResult = await _materialService.CalculateBatchAsync(items, calculationGroupId, factoryIds[0]!.Value, ct);

                if (!materialResult.Succeeded) throw new Exception(materialResult.Error);

                var materialContext = materialResult.Data;

                // =====================================================
                // BƯỚC 10: TỔNG HỢP MATERIAL VÀ LƯU SOURCE
                // =====================================================

                var aggregateResult = await _materialService.AggregateBatchAsync(materialContext, ct);

                if (!aggregateResult.Succeeded) throw new Exception(aggregateResult.Error);

                // =====================================================
                // BƯỚC 11: PHÂN BỔ TỒN KHO VẬT TƯ THEO WAREHOUSE
                // =====================================================

                var materialBalanceResult = await _materialBalanceService.AllocateBatchAsync(materialContext, ct);

                if (!materialBalanceResult.Succeeded) throw new Exception(materialBalanceResult.Error);


                // Chuyển calculation Completed cũ thành Superseded (chỉ query theo ids)
                var newCalIds = trackedEntries.Select(e => e.CalEntity.Id).ToList();
                var previousCompletedCals = await _repository.Where(
                    x => planIds.Contains(x.ProductionPlanId)
                         && !newCalIds.Contains(x.Id)
                         && !x.IsDeleted
                         && x.Status == (int)CalculationStatus.Completed,
                    ct);


                foreach (var prevCal in previousCompletedCals)
                {
                    prevCal.Status = (int)CalculationStatus.Superseded;
                    await _repository.Update(prevCal, ct);
                }

                // Hoàn thành calculation mới và cập nhật trạng thái kế hoạch
                foreach (var (planEntity, calEntity, item) in trackedEntries)
                {
                    _mapper.Map(item.Calculation, calEntity);
                    calEntity.Status = (int)CalculationStatus.Completed;
                    calEntity.InventorySnapshotDate = DateTime.Now;
                    await _repository.Update(calEntity, ct);

                    item.Calculation.Status = calEntity.Status;
                    item.Calculation.InventorySnapshotDate = calEntity.InventorySnapshotDate;

                    planEntity.Status = (int)ProductionPlanStatus.Calculated;
                    await _planRepository.Update(planEntity, ct);
                }

                return Result<List<ProductionPlanCalculationDto>>.Success(items.Select(x => x.Calculation).ToList());
            }
            catch (Exception ex)
            {
                foreach (var (_, calEntity, item) in trackedEntries)
                {
                    if (calEntity.Status == (int)CalculationStatus.Processing)
                    {
                        calEntity.Status = (int)CalculationStatus.Failed;
                        calEntity.Remark = ex.Message;
                        await _repository.Update(calEntity, CancellationToken.None);

                        item.Calculation.Status = calEntity.Status;
                        item.Calculation.Remark = calEntity.Remark;
                    }
                }

                return Result<List<ProductionPlanCalculationDto>>.Failure(ex.Message);
            }
        }

        private static readonly System.Text.RegularExpressions.Regex TrailingNumberRegex = new(@"(\d+)$", System.Text.RegularExpressions.RegexOptions.Compiled);

        private async Task<Dictionary<ulong, string>> GenerateCalculationNosAsync(List<ulong> productionPlanIds, CancellationToken ct = default)
        {
            string prefix = "CAL-";

            var calculations = await _repository.Where(x => x.CalculationNo != null && x.CalculationNo.StartsWith(prefix), ct);

            var maxNo = calculations
                .Select(x =>
                {
                    var raw = x.CalculationNo!.Substring(prefix.Length);
                    return long.TryParse(raw, out var num) ? num : 0;
                })
                .DefaultIfEmpty(0)
                .Max();

            var distinctIds = productionPlanIds.Distinct().Order().ToList();
            var dict = new Dictionary<ulong, string>();

            for (int i = 0; i < distinctIds.Count; i++)
            {
                dict.Add(distinctIds[i], $"{prefix}{maxNo + i + 1:D5}");
            }

            return dict;
        }

        private async Task<ulong> GenerateCalculationGroupAsync(CancellationToken ct = default)
        {
            ulong groupId = 1;
            var calculations = await _repository.GetAll(ct);

            if (calculations.Count > 0)
            {
                var maxGroupId = calculations.Max(x => x.CalculationGroupId) ?? 0;

                groupId = maxGroupId + 1;
            }

            return groupId;
        }
    }

    public class ProductionPlanFgBalanceService : IProductionPlanFgBalanceService
    {
        private readonly IRepository<Entities.ProductionPlanFgBalance> _repository;
        private readonly IRepository<Entities.ProductionPlanDetail> _detailRepository;
        private readonly IProcedureExecutor _proc;
        private readonly IMapper _mapper;

        public ProductionPlanFgBalanceService(
            IRepository<Entities.ProductionPlanFgBalance> repository,
            IRepository<Entities.ProductionPlanDetail> detailRepository,
            IProcedureExecutor proc,
            IMapper mapper)
        {
            _repository = repository;
            _detailRepository = detailRepository;
            _proc = proc;
            _mapper = mapper;
        }

        public async Task<Result<ProductionPlanFgBalanceDto>> CreateAsync(ProductionPlanFgBalanceRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionPlanFgBalance>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionPlanFgBalanceDto>.Success(_mapper.Map<ProductionPlanFgBalanceDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production plan FG balance {id} was not found.");
        }

        public async Task<List<ProductionPlanFgBalanceDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionPlanFgBalanceDto>>(await _repository.GetAll(ct));
        public async Task<ProductionPlanFgBalanceDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionPlanFgBalanceDto>(entity);
        }

        public async Task<Result<ProductionPlanFgBalanceDto>> UpdateAsync(ulong id, ProductionPlanFgBalanceRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionPlanFgBalanceDto>.Failure($"Production plan FG balance {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionPlanFgBalanceDto>.Success(_mapper.Map<ProductionPlanFgBalanceDto>(entity));
        }

        public async Task<Result<List<ProductionPlanInventoryBalanceDto>>> GetFinishedGoodsBalanceAsync(ulong factoryId, List<ulong> productIds, CancellationToken ct = default)
        {
            if (productIds == null || productIds.Count == 0)
            {
                return Result<List<ProductionPlanInventoryBalanceDto>>.Success(_mapper.Map<List<ProductionPlanInventoryBalanceDto>>(new List<ProductionPlanInventoryBalanceDto>()));
            }

            var param = new
            {
                p_FactoryId = factoryId,
                p_ProductIds = string.Join(",", productIds)
            };
            var data = await _proc.QueryAsync<ProductionPlanInventoryBalanceDto>("spGetProductionPlanInventory", param);
            return Result<List<ProductionPlanInventoryBalanceDto>>.Success(data);
        }

        public async Task<Result> CalculateAsync(ProductionPlan plan, ulong calculationId, List<ProductionPlanDetail> details, CancellationToken ct = default)
        {
            if (details == null || details.Count == 0) return Result.Failure("Production plan has no details.");

            var productIds = details.Select(x => x.ProductId).Distinct().ToList();

            // 1. Lấy tồn kho thành phẩm
            var inventoryResult = await GetFinishedGoodsBalanceAsync((ulong)plan.FactoryId.Value, productIds, ct);

            if (!inventoryResult.Succeeded) return Result.Failure(inventoryResult.Error);

            var inventoryBalances = inventoryResult.Data;

            // 2. Nhóm tồn kho theo sản phẩm
            var balanceGroups = inventoryBalances
                .GroupBy(x => x.ProductId)
                .ToDictionary(
                    x => x.Key,
                    x => x.OrderBy(b => b.WarehouseId).ToList());

            var snapshots = new List<Entities.ProductionPlanFgBalance>();

            var now = DateTime.Now;

            // 3. Tính tồn kho và phân bổ cho từng detail
            foreach (var detail in details)
            {
                var productId = (ulong)detail.ProductId;

                var balances = balanceGroups.TryGetValue(productId, out var rows) ? rows : new List<ProductionPlanInventoryBalanceDto>();

                decimal totalOnHand = 0;
                decimal totalReserved = 0;
                decimal totalAvailable = 0;
                decimal totalAllocated = 0;

                foreach (var balance in balances)
                {
                    var availableQty = Math.Max(0, balance.AvailableQty);

                    var remainingDemand = Math.Max(0, (detail.GrossDemandQty ?? 0) - totalAllocated);

                    var allocatedQty = Math.Min(availableQty, remainingDemand);

                    totalOnHand += balance.OnHandQty;
                    totalReserved += balance.ReservedQty;
                    totalAvailable += availableQty;
                    totalAllocated += allocatedQty;

                    snapshots.Add(new Entities.ProductionPlanFgBalance
                    {
                        ProductionPlanDetailId = detail.Id,
                        ProductionPlanCalculationId = calculationId,
                        WarehouseId = (ulong)balance.WarehouseId,
                        ProductId = (ulong)balance.ProductId,

                        OnHandQty = balance.OnHandQty,
                        ReservedQty = balance.ReservedQty,
                        BlockedQty = 0,
                        AvailableQty = availableQty,
                        AllocatedQty = allocatedQty,
                    });
                }

                // 4. Cập nhật detail
                detail.OnHandQty = totalOnHand;
                detail.ReservedQty = totalReserved;
                detail.BlockedQty = 0;
                detail.AvailableQty = totalAvailable;
                detail.AllocatedFgqty = totalAllocated;

                detail.PlannedQty = Math.Max(0, (detail.GrossDemandQty ?? 0) - totalAllocated);

                if (detail.Id > 0) await _detailRepository.Update(detail, ct);
                //var entityDetail = _mapper.Map(detail, await _detailRepository.GetById(detail.Id, ct));
                //if (entityDetail is not null) await _detailRepository.Update(entityDetail, ct);

            }

            // 5. Lưu snapshot
            await _repository.AddRange(snapshots, ct);

            return Result.Success();
        }

        public async Task<Result> CalculateBatchAsync(List<ProductionPlanCalculationItem> calItems, List<ProductionPlanInventoryBalanceDto> inventoryBalances, CancellationToken ct = default)
        {
            if (calItems == null || calItems.Count == 0) return Result.Failure("No production plans to calculate.");

            // Tồn kho còn lại dùng chung giữa các kế hoạch.
            var remainingBalances = inventoryBalances
                .GroupBy(x => new { x.ProductId, x.WarehouseId })
                .ToDictionary(
                    g => (g.Key.ProductId, g.Key.WarehouseId),
                    g => new
                    {
                        OnHandQty = g.Sum(x => x.OnHandQty),
                        ReservedQty = g.Sum(x => x.ReservedQty),
                        AvailableQty = g.Sum(x => x.AvailableQty)
                    });

            // Số lượng khả dụng còn lại sau khi phân bổ.
            var remainingQty = remainingBalances.ToDictionary(
                x => x.Key,
                x => Math.Max(0, x.Value.AvailableQty));

            try
            {
                // Các kế hoạch đã được sắp xếp theo Priority và PlanDate
                // ở CalculationService.
                foreach (var item in calItems)
                {
                    ct.ThrowIfCancellationRequested();

                    foreach (var detail in item.Details)
                    {
                        var productBalances = remainingBalances
                            .Where(x => x.Key.ProductId == (ulong)detail.ProductId)
                            .OrderBy(x => x.Key.WarehouseId)
                            .ToList();

                        decimal totalOnHand = 0;
                        decimal totalReserved = 0;
                        decimal totalAvailableBeforeAllocation = 0;
                        decimal totalAllocated = 0;

                        foreach (var balance in productBalances)
                        {
                            var key = balance.Key;
                            var original = balance.Value;

                            var availableBeforeAllocation = remainingQty[key];

                            totalOnHand += original.OnHandQty;
                            totalReserved += original.ReservedQty;
                            totalAvailableBeforeAllocation += availableBeforeAllocation;

                            var remainingDemand = Math.Max(0, (detail.GrossDemandQty ?? 0) - totalAllocated);

                            var allocatedQty = Math.Min(remainingDemand, availableBeforeAllocation);

                            totalAllocated += allocatedQty;

                            // Snapshot riêng cho từng CalculationId.
                            var snapshot = new Entities.ProductionPlanFgBalance
                            {
                                ProductionPlanDetailId = detail.Id,
                                ProductionPlanCalculationId = item.Calculation.Id,
                                ProductId = detail.ProductId,
                                WarehouseId = checked((ulong)key.WarehouseId),
                                OnHandQty = original.OnHandQty,
                                ReservedQty = original.ReservedQty,
                                AvailableQty = availableBeforeAllocation,
                                AllocatedQty = allocatedQty
                            };

                            await _repository.Add(snapshot, ct);

                            // Trừ tồn kho để kế hoạch tiếp theo không sử dụng lại.
                            remainingQty[key] -= allocatedQty;
                        }

                        detail.OnHandQty = totalOnHand;
                        detail.ReservedQty = totalReserved;
                        detail.AvailableQty = totalAvailableBeforeAllocation;
                        detail.AllocatedFgqty = totalAllocated;

                        detail.PlannedQty = Math.Max(0, (detail.GrossDemandQty ?? 0) - totalAllocated);

                        var detailEntity = await _detailRepository.GetById(detail.Id, ct);
                        if (detailEntity is not null)
                        {
                            await _detailRepository.Update(_mapper.Map(detail, detailEntity), ct);
                        }

                    }
                }

                return Result.Success();
            }
            catch (Exception ex)
            {
                return Result.Failure(ex.Message);
            }
        }
    }

    public class ProductionPlanMaterialService : IProductionPlanMaterialService
    {
        private readonly IRepository<Entities.ProductionPlanMaterial> _repository;
        private readonly IRepository<Entities.ProductionPlanMaterialSource> _sourceRepository;

        private readonly IProductionPlanBomService _bomService;
        private readonly IProductionPlanFgBalanceService _fgBalanceService;

        private readonly IMapper _mapper;

        public ProductionPlanMaterialService(
            IRepository<Entities.ProductionPlanMaterial> repository,
            IRepository<Entities.ProductionPlanMaterialSource> sourceRepository,
            IProductionPlanBomService bomService,
            IProductionPlanFgBalanceService fgBalanceService,
            IMapper mapper)
        {
            _repository = repository;
            _sourceRepository = sourceRepository;
            _bomService = bomService;
            _fgBalanceService = fgBalanceService;
            _mapper = mapper;
        }

        public async Task<Result<bool>> AggregateBatchAsync(ProductionPlanMaterialCalculationContext context, CancellationToken ct = default)
        {
            try
            {
                if (context == null) return Result<bool>.Failure("Material calculation context is null.");

                if (context.Sources.Count == 0) return Result<bool>.Success(true);

                // 1. Gom Source theo ProductId + UnitId.
                var groups = context.Sources
                    .GroupBy(x => new
                    {
                        x.ProductId,
                        x.UnitId
                    })
                    .ToList();

                var materialMap = new Dictionary<(ulong ProductId, ulong UnitId), Entities.ProductionPlanMaterial>();

                // 2. Tạo Material.
                foreach (var group in groups)
                {
                    ct.ThrowIfCancellationRequested();

                    var material = new Entities.ProductionPlanMaterial
                    {
                        CalculationGroupId = context.CalculationGroupId,

                        ProductId = group.Key.ProductId,
                        UnitId = group.Key.UnitId,

                        RequiredQty = group.Sum(x => x.RequiredQty),

                        ReservedQty = 0,
                        OnHandQty = 0,
                        BlockedQty = 0,
                        AvailableQty = 0,
                        IncomingQty = 0,

                        ShortageQty = group.Sum(x => x.RequiredQty),

                        Status = 1,
                        IsDeleted = false
                    };

                    await _repository.Add(material, ct);

                    materialMap.Add((group.Key.ProductId, group.Key.UnitId), material);

                    context.Materials.Add(material);
                }

                // 3. Tạo Source theo thứ tự node cha trước node con.
                var sourceMap = new Dictionary<string, ulong>();

                var pendingSources = context.Sources.OrderBy(x => x.Level).ToList();

                foreach (var source in pendingSources)
                {
                    ct.ThrowIfCancellationRequested();

                    var material = materialMap[(source.ProductId, source.UnitId)];

                    ulong? parentSourceId = null;

                    if (source.ParentNodeKey != null)
                    {
                        if (!sourceMap.TryGetValue(source.ParentNodeKey, out var parentId))
                        {
                            throw new InvalidOperationException($"Parent Source not found: {source.ParentNodeKey}");
                        }

                        parentSourceId = parentId;
                    }

                    var entity = new Entities.ProductionPlanMaterialSource
                    {
                        ProductionPlanMaterialId = material.Id,

                        ProductionPlanDetailId = source.ProductionPlanDetailId,

                        ProductionPlanCalculationId = checked((long)source.ProductionPlanCalculationId),

                        Bomid = source.BomId,
                        Bomversion = source.BomVersion,
                        BomdetailId = source.BomDetailId,

                        ParentProductId = source.ParentProductId,
                        ProductId = source.ProductId,

                        ParentSourceId = parentSourceId,

                        Level = source.Level,
                        Path = source.Path,

                        QtyPer = source.QtyPer,
                        ScrapRate = source.ScrapRate,
                        RequiredQty = source.RequiredQty,

                        UnitId = source.UnitId,

                        FixedScrapQty = source.FixedScrapQty,
                        ParentRequiredQty = source.ParentRequiredQty,

                        IsDeleted = false
                    };

                    await _sourceRepository.Add(entity, ct);

                    sourceMap.Add(source.NodeKey, entity.Id);
                }

                return Result<bool>.Success(true);
            }
            catch (Exception ex)
            {
                return Result<bool>.Failure(ex.Message);
            }
        }

        public async Task<Result<ProductionPlanMaterialCalculationContext>> CalculateBatchAsync(List<ProductionPlanCalculationItem> items, ulong calculationGroupId, ulong factoryId, CancellationToken ct = default)
        {
            try
            {
                if (items == null || items.Count == 0) return Result<ProductionPlanMaterialCalculationContext>.Failure("No calculation items.");

                var context = new ProductionPlanMaterialCalculationContext
                {
                    CalculationGroupId = calculationGroupId,
                    FactoryId = factoryId
                };

                // 1. Lấy các sản phẩm cần sản xuất sau bước FG.
                var rootProductIds = items
                    .SelectMany(x => x.Details)
                    .Select(x => checked((ulong)x.ProductId))
                    .Distinct()
                    .ToList();

                // 2. Tải trước toàn bộ cây BOM.
                var graphResult = await _bomService.LoadBomGraphAsync(rootProductIds, ct);

                if (!graphResult.Succeeded) throw new Exception(graphResult.Error);

                var bomGraph = graphResult.Data;

                // 3. Thu thập tất cả ProductId có thể xuất hiện trong BOM.
                var materialProductIds = bomGraph.Values
                    .SelectMany(x => x.Details)
                    .Select(x => x.ProductId)
                    .Concat(rootProductIds)
                    .Distinct()
                    .ToList();

                // 4. Lấy tồn kho một lần.
                var inventoryResult = await _fgBalanceService.GetFinishedGoodsBalanceAsync(factoryId, materialProductIds, ct);

                if (!inventoryResult.Succeeded) throw new Exception(inventoryResult.Error);

                context.Inventory = inventoryResult.Data;

                // 5. Duyệt theo thứ tự kế hoạch đã được Calculation Service sắp xếp.
                foreach (var item in items)
                {
                    ct.ThrowIfCancellationRequested();

                    var planId = checked((ulong)item.Plan.Id);
                    var calculationId = checked((ulong)item.Calculation.Id);

                    foreach (var detail in item.Details)
                    {
                        ct.ThrowIfCancellationRequested();

                        // Phải thay ProductionQty bằng property thực tế
                        // thể hiện số lượng còn cần sản xuất sau bước FG.
                        var productionQty = GetRemainingProductionQty(detail);

                        if (productionQty <= 0) continue;

                        var productId = checked((ulong)detail.ProductId);

                        // 6. Bung BOM. Callback phân bổ tồn kho từng node.
                        var explosionResult = await _bomService.ExplodeAsync(productId, productionQty, bomGraph, async (node, token) =>
                            {
                                token.ThrowIfCancellationRequested();

                                // Phân bổ tồn kho cho cả bán thành phẩm
                                // và vật tư lá để không sử dụng trùng stock.
                                return AllocateFromSnapshot(context, node.ProductId, node.UnitId, node.RequiredQty);
                            },
                            ct);

                        if (!explosionResult.Succeeded) throw new Exception(explosionResult.Error);

                        // 7. Chuyển các node sang Source Draft.
                        foreach (var node in explosionResult.Data)
                        {
                            context.Sources.Add(new ProductionPlanMaterialSourceDraft
                            {
                                NodeKey = node.NodeKey,
                                ParentNodeKey = node.ParentNodeKey,

                                ProductionPlanDetailId = checked((ulong)detail.Id),
                                ProductionPlanCalculationId = calculationId,

                                BomId = node.BomId,
                                BomVersion = node.BomVersion,
                                BomDetailId = node.BomDetailId,

                                ParentProductId = node.ParentProductId,
                                ProductId = node.ProductId,

                                Level = node.Level,
                                Path = node.Path,

                                QtyPer = node.QtyPer,
                                ScrapRate = node.ScrapRate,

                                // Lưu nhu cầu gộp của node.
                                RequiredQty = node.RequiredQty,

                                UnitId = node.UnitId,

                                FixedScrapQty = node.FixedScrapQty,
                                ParentRequiredQty = node.ParentRequiredQty
                            });
                        }
                    }
                }

                return Result<ProductionPlanMaterialCalculationContext>.Success(context);
            }
            catch (Exception ex)
            {
                return Result<ProductionPlanMaterialCalculationContext>.Failure(ex.Message);
            }
        }

        public async Task<Result<ProductionPlanMaterialDto>> CreateAsync(ProductionPlanMaterialRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionPlanMaterial>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionPlanMaterialDto>.Success(_mapper.Map<ProductionPlanMaterialDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production plan material {id} was not found.");
        }

        public async Task<List<ProductionPlanMaterialDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionPlanMaterialDto>>(await _repository.GetAll(ct));
        public async Task<ProductionPlanMaterialDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionPlanMaterialDto>(entity);
        }

        public async Task<Result<ProductionPlanMaterialDto>> UpdateAsync(ulong id, ProductionPlanMaterialRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionPlanMaterialDto>.Failure($"Production plan material {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionPlanMaterialDto>.Success(_mapper.Map<ProductionPlanMaterialDto>(entity));
        }

        private decimal AllocateFromSnapshot(ProductionPlanMaterialCalculationContext context, ulong productId, ulong unitId, decimal requiredQty)
        {
            var remainingQty = requiredQty;

            var stocks = context.Inventory
                .Where(x =>
                    x.ProductId == productId &&
                    x.UnitId == unitId)
                .OrderBy(x => x.WarehouseId)
                .ToList();

            foreach (var stock in stocks)
            {
                if (remainingQty <= 0)
                    break;

                var allocation = context.Allocations.FirstOrDefault(x =>
                    x.ProductId == productId &&
                    x.UnitId == unitId &&
                    x.WarehouseId == stock.WarehouseId);

                if (allocation == null)
                {
                    allocation = new ProductionPlanMaterialAllocationDto
                    {
                        ProductId = productId,
                        UnitId = unitId,
                        WarehouseId = stock.WarehouseId,

                        OnHandQty = stock.OnHandQty,
                        ReservedQty = stock.ReservedQty,
                        BlockedQty = stock.BlockedQty,

                        AvailableQty = stock.AvailableQty,
                        IncomingQty = stock.IncomingQty
                    };

                    context.Allocations.Add(allocation);
                }

                var remainingAvailable = Math.Max(
                    0,
                    allocation.AvailableQty - allocation.AllocatedQty);

                var allocatedQty = Math.Min(
                    remainingQty,
                    remainingAvailable);

                allocation.AllocatedQty += allocatedQty;

                remainingQty -= allocatedQty;
            }

            return remainingQty;
        }

        private decimal GetRemainingProductionQty(ProductionPlanDetailDto detail)
        {
            // Thay bằng đúng property mà FG Service đã cập nhật.
            // Không dùng trực tiếp PlannedQty nếu đã trừ tồn kho thành phẩm.
            return detail.AllocatedFgqty ?? 0M;
        }
    }

    public class ProductionPlanMaterialSourceService : IProductionPlanMaterialSourceService
    {
        private readonly IRepository<Entities.ProductionPlanMaterialSource> _repository;
        private readonly IMapper _mapper;

        public ProductionPlanMaterialSourceService(
            IRepository<Entities.ProductionPlanMaterialSource> repository,
            IMapper mapper)
        {
            _repository = repository;
            _mapper = mapper;
        }

        public async Task<Result<ProductionPlanMaterialSourceDto>> CreateAsync(ProductionPlanMaterialSourceRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionPlanMaterialSource>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionPlanMaterialSourceDto>.Success(_mapper.Map<ProductionPlanMaterialSourceDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production plan material source {id} was not found.");
        }

        public async Task<List<ProductionPlanMaterialSourceDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionPlanMaterialSourceDto>>(await _repository.GetAll(ct));
        public async Task<ProductionPlanMaterialSourceDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionPlanMaterialSourceDto>(entity);
        }

        public async Task<Result<ProductionPlanMaterialSourceDto>> UpdateAsync(ulong id, ProductionPlanMaterialSourceRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionPlanMaterialSourceDto>.Failure($"Production plan material source {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionPlanMaterialSourceDto>.Success(_mapper.Map<ProductionPlanMaterialSourceDto>(entity));
        }
    }

    public class ProductionPlanMaterialBalanceService : IProductionPlanMaterialBalanceService
    {
        private readonly IRepository<Entities.ProductionPlanMaterialBalance> _repository;
        private readonly IRepository<Entities.ProductionPlanMaterial> _materialRepository;
        private readonly IMapper _mapper;

        public ProductionPlanMaterialBalanceService(
            IRepository<Entities.ProductionPlanMaterialBalance> repository,
            IRepository<Entities.ProductionPlanMaterial> materialRepository,
            IMapper mapper)
        {
            _repository = repository;
            _materialRepository = materialRepository;
            _mapper = mapper;
        }

        public async Task<Result<bool>> AllocateBatchAsync(ProductionPlanMaterialCalculationContext context, CancellationToken ct = default)
        {
            try
            {
                if (context == null) return Result<bool>.Failure("Material calculation context is null.");

                if (context.CalculationGroupId == 0) return Result<bool>.Failure("CalculationGroupId is required.");

                // ================================================
                // BƯỚC 1: LẤY MATERIAL THEO GROUP
                // ================================================

                var materials = _mapper.Map<List<ProductionPlanMaterialDto>>
                    (await _materialRepository.Where(x => x.CalculationGroupId == context.CalculationGroupId && !x.IsDeleted, ct));

                if (materials.Count == 0) return Result<bool>.Success(true);

                // ================================================
                // BƯỚC 2: DUYỆT TỪNG MATERIAL
                // ================================================

                foreach (var material in materials)
                {
                    ct.ThrowIfCancellationRequested();

                    var productId = material.ProductId;
                    var unitId = material.UnitId;

                    // Tồn kho của sản phẩm tại tất cả Warehouse.
                    var stocks = context.Inventory
                        .Where(x =>
                            x.ProductId == productId &&
                            x.UnitId == unitId)
                        .ToList();

                    // Kết quả phân bổ đã được tính ở Bước 3.
                    var allocations = context.Allocations
                        .Where(x =>
                            x.ProductId == productId &&
                            x.UnitId == unitId)
                        .ToList();

                    // ============================================
                    // BƯỚC 3: TÍNH TỔNG TỒN KHO
                    // ============================================

                    material.OnHandQty = stocks.Sum(x => x.OnHandQty);

                    material.ReservedQty = stocks.Sum(x => x.ReservedQty);

                    material.BlockedQty = stocks.Sum(x => x.BlockedQty);

                    material.AvailableQty = stocks.Sum(x => x.AvailableQty);

                    material.IncomingQty = stocks.Sum(x => x.IncomingQty);

                    // ============================================
                    // BƯỚC 4: LƯU BALANCE THEO WAREHOUSE
                    // ============================================

                    foreach (var stock in stocks)
                    {
                        var allocation = allocations.FirstOrDefault(x => x.WarehouseId == stock.WarehouseId);

                        var allocatedQty = allocation?.AllocatedQty ?? 0;

                        var balance = new Entities.ProductionPlanMaterialBalance
                        {
                            ProductionPlanMaterialId = material.Id,
                            ProductionPlanCalculationId = null,
                            WarehouseId = stock.WarehouseId,
                            ProductId = material.ProductId,
                            OnHandQty = stock.OnHandQty,
                            ReservedQty = stock.ReservedQty,
                            BlockedQty = stock.BlockedQty,
                            AvailableQty = stock.AvailableQty,
                            IncomingQty = stock.IncomingQty,
                            AllocatedQty = allocatedQty,

                            // Shortage được tính ở cấp Material,
                            // không phân bổ giả định xuống từng Warehouse.
                            ShortageQty = 0,
                            IsDeleted = false
                        };

                        await _repository.Add(balance, ct);
                    }

                    // ============================================
                    // BƯỚC 5: TÍNH SHORTAGE CỦA MATERIAL
                    // ============================================

                    var totalAllocated = allocations.Sum(x => x.AllocatedQty);

                    material.ShortageQty = Math.Max(0, material.RequiredQty - totalAllocated - material.IncomingQty);

                    // ============================================
                    // BƯỚC 6: CẬP NHẬT STATUS
                    // ============================================

                    material.Status = CalculateMaterialStatus(material);

                    var materialEnity = await _materialRepository.GetById(material.Id, ct);
                    if (materialEnity is not null) await _materialRepository.Update(_mapper.Map(material, materialEnity), ct);

                    //await _materialRepository.Update(material, ct);
                }

                return Result<bool>.Success(true);
            }
            catch (Exception ex)
            {
                return Result<bool>.Failure(ex.Message);
            }
        }

        public async Task<Result<ProductionPlanMaterialBalanceDto>> CreateAsync(ProductionPlanMaterialBalanceRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionPlanMaterialBalance>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionPlanMaterialBalanceDto>.Success(_mapper.Map<ProductionPlanMaterialBalanceDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production plan material balance {id} was not found.");
        }

        public async Task<List<ProductionPlanMaterialBalanceDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionPlanMaterialBalanceDto>>(await _repository.GetAll(ct));
        public async Task<ProductionPlanMaterialBalanceDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionPlanMaterialBalanceDto>(entity);
        }

        public async Task<Result<ProductionPlanMaterialBalanceDto>> UpdateAsync(ulong id, ProductionPlanMaterialBalanceRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionPlanMaterialBalanceDto>.Failure($"Production plan material balance {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionPlanMaterialBalanceDto>.Success(_mapper.Map<ProductionPlanMaterialBalanceDto>(entity));
        }

        private int CalculateMaterialStatus(ProductionPlanMaterialDto material)
        {
            if (material.RequiredQty <= 0) return (int)ProductionPlanMaterialStatus.NotChecked;

            if (material.ShortageQty <= 0) return (int)ProductionPlanMaterialStatus.Available;

            var allocatedQty = material.RequiredQty - material.ShortageQty - material.IncomingQty;

            if (allocatedQty <= 0) return (int)ProductionPlanMaterialStatus.Insufficient;
            return (int)ProductionPlanMaterialStatus.PartiallyAvailable;
        }
    }

    public class ProductionPlanBomService : IProductionPlanBomService
    {
        private readonly IRepository<Entities.Bom> _bomRepository;
        private readonly IRepository<Entities.BomDetail> _bomDetailRepository;

        private const int MaxBomLevel = 20;

        public ProductionPlanBomService(
            IRepository<Entities.Bom> bomRepository,
            IRepository<Entities.BomDetail> bomDetailRepository)
        {
            _bomRepository = bomRepository;
            _bomDetailRepository = bomDetailRepository;
        }

        public async Task<Result<Dictionary<ulong, BomDefinitionDto>>> LoadBomGraphAsync(List<ulong> rootProductIds, CancellationToken ct = default)
        {
            try
            {
                var graph = new Dictionary<ulong, BomDefinitionDto>();

                var frontier = rootProductIds.Distinct().ToList();

                while (frontier.Count > 0)
                {
                    ct.ThrowIfCancellationRequested();

                    frontier = frontier
                        .Where(x => !graph.ContainsKey(x))
                        .Distinct()
                        .ToList();

                    if (frontier.Count == 0) break;

                    // Lấy BOM hoạt động của tất cả sản phẩm ở cấp hiện tại.
                    var boms = await _bomRepository.Where(x => frontier.Contains(checked((ulong)x.ProductId!.Value)) && !x.IsDeleted && x.IsActive == true, ct);

                    var duplicateBom = boms
                        .GroupBy(x => checked((ulong)x.ProductId!.Value))
                        .FirstOrDefault(x => x.Count() > 1);

                    if (duplicateBom != null) throw new InvalidOperationException($"Product {duplicateBom.Key} has multiple active BOMs.");


                    if (boms.Count == 0) break;

                    var bomIds = boms
                        .Select(x => x.Id)
                        .ToList();

                    var details = await _bomDetailRepository.Where(
                        x => bomIds.Contains((ulong)x.BomId!.Value)
                             && !x.IsDeleted,
                        ct);

                    var detailLookup = details.ToLookup(x => x.BomId);

                    var nextProductIds = new List<ulong>();

                    foreach (var bom in boms)
                    {
                        var productId = checked((ulong)bom.ProductId!.Value);

                        var definition = new BomDefinitionDto
                        {
                            BomId = bom.Id,
                            ProductId = productId,
                            Version = bom.Version
                        };

                        foreach (var detail in detailLookup[(long)bom.Id])
                        {
                            if (detail.ProductId == null ||
                                detail.ProductId <= 0 ||
                                detail.Quantity == null ||
                                detail.Quantity <= 0 ||
                                detail.UnitId == null ||
                                detail.UnitId <= 0)
                            {
                                throw new InvalidOperationException($"Invalid BOM Detail {detail.Id}.");
                            }

                            var childProductId = checked((ulong)detail.ProductId.Value);

                            definition.Details.Add(new BomDefinitionDetailDto
                            {
                                BomDetailId = detail.Id,
                                ProductId = childProductId,
                                Quantity = detail.Quantity.Value,
                                ScrapRate = Convert.ToDecimal(detail.ScrapRate ?? 0),
                                FixedScrapQty = Convert.ToDecimal(detail.FixedScrapQty ?? 0),
                                UnitId = checked((ulong)detail.UnitId.Value)
                            });

                            nextProductIds.Add(childProductId);
                        }

                        if (definition.Details.Count == 0)
                        {
                            throw new InvalidOperationException($"BOM {bom.Id} has no active details.");
                        }

                        graph.Add(productId, definition);
                    }

                    frontier = nextProductIds
                        .Distinct()
                        .Where(x => !graph.ContainsKey(x))
                        .ToList();
                }

                return Result<Dictionary<ulong, BomDefinitionDto>>.Success(graph);
            }
            catch (Exception ex)
            {
                return Result<Dictionary<ulong, BomDefinitionDto>>.Failure(ex.Message);
            }
        }

        public async Task<Result<List<BomExplosionNode>>> ExplodeAsync(
            ulong productId,
            decimal requiredQty,
            Dictionary<ulong, BomDefinitionDto> bomGraph,
            Func<BomExplosionNode, CancellationToken, Task<decimal>> getQtyToExplode,
            CancellationToken ct = default)
        {
            try
            {
                var nodes = new List<BomExplosionNode>();
                var currentPath = new HashSet<ulong>();

                await ExplodeProductAsync(
                    productId,
                    requiredQty,
                    null,
                    1,
                    productId.ToString(),
                    bomGraph,
                    getQtyToExplode,
                    currentPath,
                    nodes,
                    ct);

                return Result<List<BomExplosionNode>>.Success(nodes);
            }
            catch (Exception ex)
            {
                return Result<List<BomExplosionNode>>.Failure(ex.Message);
            }
        }

        private async Task ExplodeProductAsync(
            ulong productId,
            decimal requiredQty,
            string? parentNodeKey,
            int level,
            string parentPath,
            Dictionary<ulong, BomDefinitionDto> bomGraph,
            Func<BomExplosionNode, CancellationToken, Task<decimal>> getQtyToExplode,
            HashSet<ulong> currentPath,
            List<BomExplosionNode> nodes,
            CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            if (level > MaxBomLevel) throw new InvalidOperationException($"BOM exceeds maximum level {MaxBomLevel}.");

            if (!currentPath.Add(productId)) throw new InvalidOperationException($"Circular BOM detected at ProductId {productId}.");

            try
            {
                if (!bomGraph.TryGetValue(productId, out var bom)) return;

                foreach (var detail in bom.Details)
                {
                    ct.ThrowIfCancellationRequested();

                    var baseQty = requiredQty * detail.Quantity;

                    // Tạm dùng quy ước ScrapRate là tỷ lệ thập phân.
                    var childRequiredQty = baseQty * (1 + detail.ScrapRate / 100) + detail.FixedScrapQty;

                    var childHasBom = bomGraph.ContainsKey(detail.ProductId);

                    var node = new BomExplosionNode
                    {
                        BomId = bom.BomId,
                        BomVersion = bom.Version,

                        BomDetailId = detail.BomDetailId,

                        ParentProductId = productId,
                        ProductId = detail.ProductId,

                        ParentNodeKey = parentNodeKey,

                        Level = level,
                        Path = $"{parentPath}/{detail.ProductId}",

                        QtyPer = detail.Quantity,
                        ScrapRate = detail.ScrapRate,
                        FixedScrapQty = detail.FixedScrapQty,

                        ParentRequiredQty = requiredQty,
                        RequiredQty = childRequiredQty,

                        UnitId = detail.UnitId,
                        HasBom = childHasBom
                    };

                    nodes.Add(node);

                    // Callback của Material Service:
                    // phân bổ tồn kho và trả về số lượng còn thiếu.
                    var qtyToExplode = await getQtyToExplode(node, ct);

                    node.QtyToExplode = qtyToExplode;

                    if (qtyToExplode < 0 || qtyToExplode > childRequiredQty)
                    {
                        throw new InvalidOperationException(
                            $"Invalid explosion quantity for ProductId {detail.ProductId}.");
                    }

                    // Chỉ bung BOM nếu có BOM và còn thiếu.
                    if (childHasBom && qtyToExplode > 0)
                    {
                        await ExplodeProductAsync(
                            detail.ProductId,
                            qtyToExplode,
                            node.NodeKey,
                            level + 1,
                            node.Path,
                            bomGraph,
                            getQtyToExplode,
                            currentPath,
                            nodes,
                            ct);
                    }
                }
            }
            finally
            {
                currentPath.Remove(productId);
            }
        }
    }

    public class ProductionPlanMaterialReservationService : IProductionPlanMaterialReservationService
    {
        private readonly IRepository<Entities.ProductionPlanMaterialReservation> _repository;
        private readonly IRepository<Entities.ProductionPlanMaterialReservationDetail> _detailRepository;

        private readonly IRepository<Entities.ProductionPlanMaterial> _materialRepository;

        private readonly IInventoryReservationService _inventoryReservationRepository;
        private readonly IProductionPlanFgBalanceService _fgBalanceService;

        private readonly IMapper _mapper;

        public ProductionPlanMaterialReservationService(
            IRepository<Entities.ProductionPlanMaterialReservation> repository,
            IRepository<Entities.ProductionPlanMaterialReservationDetail> detailRepository,
            IRepository<Entities.ProductionPlanMaterial> materialRepository,
            IInventoryReservationService inventoryReservationRepository,
            IProductionPlanFgBalanceService fgBalanceService,
            IMapper mapper)
        {
            _repository = repository;
            _detailRepository = detailRepository;
            _materialRepository = materialRepository;
            _inventoryReservationRepository = inventoryReservationRepository;
            _fgBalanceService = fgBalanceService;
            _mapper = mapper;
        }

        public async Task<Result<ProductionPlanMaterialReservationDto>> CreateAsync(ProductionPlanMaterialReservationRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionPlanMaterialReservation>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionPlanMaterialReservationDto>.Success(_mapper.Map<ProductionPlanMaterialReservationDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production plan material reservation {id} was not found.");
        }

        public async Task<List<ProductionPlanMaterialReservationDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionPlanMaterialReservationDto>>(await _repository.GetAll(ct));

        public async Task<Result<ProductionPlanMaterialReservationDto>> GetByGroupAsync(ulong calculationGroupId, CancellationToken ct = default)
        {
            try
            {
                //var header = await _repository.GetByGroupAsync(calculationGroupId, ct);
                var reservation = await _repository.FirstOrDefault(x => x.CalculationGroupId == calculationGroupId, ct);

                if (reservation == null) return Result<ProductionPlanMaterialReservationDto>.Failure("CalculationGroup chưa có Reservation.");

                //var details = await _repository.GetDetailsByReservationIdAsync(header.Id, ct);
                var details = await _detailRepository.Where(x => x.ProductionPlanMaterialReservationId == reservation.Id, ct);

                return Result<ProductionPlanMaterialReservationDto>.Success(MapToDto(reservation, details));
            }
            catch (Exception ex)
            {
                return Result<ProductionPlanMaterialReservationDto>.Failure(ex.Message);
            }
        }

        public async Task<ProductionPlanMaterialReservationDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionPlanMaterialReservationDto>(entity);
        }

        public async Task<Result<bool>> ReleaseAsync(ulong reservationDetailId, decimal quantity, CancellationToken ct = default)
        {
            try
            {
                if (quantity <= 0) return Result<bool>.Failure("Số lượng nhả phải lớn hơn 0.");


                //var detail = await _repository.GetDetailByIdAsync(reservationDetailId, ct);
                var detail = await _detailRepository.GetById(reservationDetailId, ct);

                if (detail == null || detail.IsDeleted)
                {
                    return Result<bool>.Failure("Không tìm thấy Reservation Detail.");
                }

                if (!detail.InventoryReservationId.HasValue)
                {
                    return Result<bool>.Failure("Detail không liên kết với Inventory Reservation.");
                }

                var activeQty = detail.ReservedQty - detail.ReleasedQty;

                if (activeQty <= 0) return Result<bool>.Failure("Reservation này đã được nhả hết.");


                if (quantity > activeQty)
                {
                    return Result<bool>.Failure($"Số lượng nhả vượt quá số lượng đang giữ. " + $"Số lượng có thể nhả: {activeQty}.");
                }

                // Nhả tồn kho thông qua module Inventory.
                var releaseResult = await _inventoryReservationRepository.ReleaseReservationAsync(detail.InventoryReservationId.Value, quantity, ct);

                if (!releaseResult.Succeeded) return Result<bool>.Failure(releaseResult.Error);


                var actualReleasedQty = releaseResult.Data;

                if (actualReleasedQty <= 0 || actualReleasedQty > activeQty)
                {
                    throw new InvalidOperationException("Số lượng Inventory Reservation trả về không hợp lệ.");
                }

                detail.ReleasedQty += actualReleasedQty;

                detail.Status =
                    detail.ReleasedQty >= detail.ReservedQty
                        ? (int)ProductionPlanMaterialReservationDetailStatus.Released
                        : (int)ProductionPlanMaterialReservationDetailStatus
                            .PartiallyReleased;

                //await _repository.UpdateDetailAsync(detail, ct);
                //await _repository.SaveChangesAsync(ct);

                await _detailRepository.Update(detail, ct);

                // Cập nhật trạng thái Header.
                //var reservationDetails = await _repository.GetDetailsByReservationIdAsync(detail.ReservationId, ct);
                var reservationDetails = await _detailRepository.Where(x => x.ProductionPlanMaterialReservationId == detail.ProductionPlanMaterialReservationId, ct);

                //var header = await GetHeaderByIdAsync(detail.ReservationId, ct);
                var reservation = await _repository.GetById(detail.ProductionPlanMaterialReservationId, ct);

                if (reservation == null) throw new InvalidOperationException("Không tìm thấy Reservation Header.");


                var totalReserved = reservationDetails.Sum(x => x.ReservedQty);
                var totalReleased = reservationDetails.Sum(x => x.ReleasedQty);

                if (totalReserved <= totalReleased) reservation.Status = (int)ProductionPlanMaterialReservationStatus.Released;
                else if (totalReleased > 0) reservation.Status = (int)ProductionPlanMaterialReservationStatus.PartiallyReleased;

                //reservation.UpdatedDate = DateTime.Now;

                //await _repository.UpdateHeaderAsync(header, ct);
                //await _repository.SaveChangesAsync(ct);
                await _repository.Update(reservation, ct);
                return Result<bool>.Success(true);
            }
            catch (Exception ex)
            {
                return Result<bool>.Failure(ex.Message);
            }
        }

        public async Task<Result<ProductionPlanMaterialReservationDto>> ReserveBatchAsync(ProductionPlanMaterialReservationRequest request, CancellationToken ct = default)
        {
            try
            {
                var calculationGroupId = request.CalculationGroupId;
                // 1. Kiểm tra Reservation đã tồn tại chưa.
                var existing = await _repository.Where(x => x.CalculationGroupId == calculationGroupId && !x.IsDeleted, ct);

                if (existing.Any())
                {
                    return Result<ProductionPlanMaterialReservationDto>.Failure("CalculationGroup đã có Reservation. Không thể tạo Reservation mới.");
                }

                // 2. Lấy danh sách vật tư đã tổng hợp của CalculationGroup.
                var materials = await _materialRepository.Where(x => x.CalculationGroupId == calculationGroupId && !x.IsDeleted, ct);

                if (materials == null || materials.Count == 0)
                {
                    return Result<ProductionPlanMaterialReservationDto>.Failure("Không tìm thấy danh sách vật tư của CalculationGroup.");
                }

                // 3. Lấy FactoryId của CalculationGroup.
                // Phải kiểm tra tất cả Plan trong Group thuộc cùng một Factory.
                //var factoryId = await GetFactoryIdByGroupAsync(calculationGroupId, ct);

                //if (factoryId == 0)
                //{
                //    return Result<ProductionPlanMaterialReservationDto>.Failure("Không xác định được Factory của CalculationGroup.");
                //}

                // 4. Tạo Header.
                var reservation = new Entities.ProductionPlanMaterialReservation
                {
                    ReservationNo = GenerateReservationNo(),
                    CalculationGroupId = calculationGroupId,
                    ReservationDate = DateTime.Now,
                    Status = (int)ProductionPlanMaterialReservationStatus.Draft
                };

                await _repository.Add(reservation, ct);
                //await _repository.SaveChangesAsync(ct);

                // 5. Giữ tồn kho cho từng vật tư.
                // Lấy tồn kho mới nhất, không dùng snapshot lúc Calculation.
                //var lotsResult = await _materialInventoryService.GetAvailableLotsAsync(factoryId, material.ProductId, material.UnitId, ct);

                var productIds = materials.Select(x => x.ProductId).Distinct().ToList();
                var lotsResult = await _fgBalanceService.GetFinishedGoodsBalanceAsync(0, productIds, ct);

                if (!lotsResult.Succeeded) throw new InvalidOperationException(lotsResult.Error);

                foreach (var material in materials)
                {
                    ct.ThrowIfCancellationRequested();

                    var requiredQty = material.RequiredQty;

                    if (requiredQty <= 0) continue;



                    var remainingQty = requiredQty;

                    // Ưu tiên lô có tồn khả dụng, sau đó theo WarehouseId và LotId.
                    var lots = lotsResult.Data
                        .Where(x => x.AvailableQty > 0)
                        .OrderBy(x => x.WarehouseId)
                        .ThenBy(x => x.InventoryLotId)
                        .ToList();

                    foreach (var lot in lots)
                    {
                        if (remainingQty <= 0) break;

                        var requestedQty = Math.Min(remainingQty, lot.AvailableQty);

                        if (requestedQty <= 0) continue;

                        // 5.1. Tạo Detail trước để lấy Id làm ReferenceId.
                        var detail = new Entities.ProductionPlanMaterialReservationDetail
                        {
                            ProductionPlanMaterialReservationId = reservation.Id,
                            ProductionPlanMaterialId = material.Id,

                            InventoryLotId = lot.InventoryLotId,
                            WarehouseId = lot.WarehouseId,
                            ProductId = material.ProductId,

                            RequestedQty = requestedQty,
                            ReservedQty = 0,
                            ReleasedQty = 0,

                            Status = (int)ProductionPlanMaterialReservationDetailStatus.Reserved
                        };

                        await _detailRepository.Add(detail, ct);

                        // 5.2. Gọi Inventory Reservation hiện tại.
                        // Service này tự cập nhật ReservedQuantity /
                        // AvailableQuantity. MES không cập nhật lại.
                        var inventoryResult =
                            await _inventoryReservationRepository
                                .CreateAsync(
                                    new InventoryReservationRequest
                                    {
                                        ProductId = (long)material.ProductId,
                                        WarehouseId = (long)lot.WarehouseId,
                                        InventoryLotId = (long)lot.InventoryLotId,
                                        Quantity = requestedQty,
                                        ReferenceType = INVENTORY_RESERVATION_REFERENCE_TYPE.PRODUCTION_PLAN_MATERIAL.ToString(),
                                        ReferenceId = (long)detail.Id,
                                        Status = INVENTORY_RESERVATION_STATUS.ACTIVE.ToString()
                                    },
                                    ct);

                        if (!inventoryResult.Succeeded)
                        {
                            // Nếu tồn kho vừa bị nghiệp vụ khác giữ,
                            // Inventory service có thể trả về lỗi.
                            // Không tự ý bỏ qua lỗi hệ thống hoặc lỗi dữ liệu.
                            throw new InvalidOperationException(inventoryResult.Error);
                        }

                        var actualReservedQty = inventoryResult.Data.Quantity;

                        if (actualReservedQty <= 0)
                        {
                            //detail.IsDeleted = true;
                            //await _repository.UpdateDetailAsync(detail, ct);
                            //await _repository.SaveChangesAsync(ct);
                            await _detailRepository.DeleteById(detail.Id, ct);
                            continue;
                        }

                        // 5.3. Liên kết với inventory_reservation.
                        detail.InventoryReservationId = inventoryResult.Data.Id;

                        detail.ReservedQty = actualReservedQty ?? 0M;

                        detail.Status = (int)ProductionPlanMaterialReservationDetailStatus.Reserved;

                        //await _repository.UpdateDetailAsync(detail, ct);
                        //await _repository.SaveChangesAsync(ct);

                        await _detailRepository.Update(detail, ct);

                        remainingQty -= (actualReservedQty ?? 0M);
                    }
                }

                // 6. Cập nhật trạng thái Header.
                var details = await _detailRepository.Where(x => x.ProductionPlanMaterialReservationId == reservation.Id && !x.IsDeleted, ct);

                var totalRequested = details.Sum(x => x.RequestedQty);
                var totalReserved = details.Sum(x => x.ReservedQty);

                var allMaterialsReserved = materials.All(material =>
                {
                    var reservedQty = details
                        .Where(x => x.ProductionPlanMaterialId == material.Id)
                        .Sum(x => x.ReservedQty);

                    return reservedQty >= material.RequiredQty;
                });

                var reservationStatus = totalReserved <= 0
                    ? ProductionPlanMaterialReservationStatus.Draft
                    : allMaterialsReserved
                        ? ProductionPlanMaterialReservationStatus.Reserved
                        : ProductionPlanMaterialReservationStatus.PartiallyReserved;

                //reservation.Status = GetReservationStatus(totalRequested, totalReserved, details);
                reservation.Status = (int)reservationStatus;

                //reservation.UpdatedDate = DateTime.Now;

                //await _repository.UpdateHeaderAsync(reservation, ct);
                //await _repository.SaveChangesAsync(ct);

                await _repository.Update(reservation, ct);

                return Result<ProductionPlanMaterialReservationDto>.Success(MapToDto(reservation, details));
            }
            catch (Exception ex)
            {
                return Result<ProductionPlanMaterialReservationDto>.Failure(ex.Message);
            }
        }

        public async Task<Result<ProductionPlanMaterialReservationDto>> UpdateAsync(ulong id, ProductionPlanMaterialReservationRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionPlanMaterialReservationDto>.Failure($"Production plan material reservation {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionPlanMaterialReservationDto>.Success(_mapper.Map<ProductionPlanMaterialReservationDto>(entity));
        }

        private static int GetReservationStatus(decimal totalRequested, decimal totalReserved, List<Entities.ProductionPlanMaterialReservationDetail> details)
        {
            if (totalReserved <= 0) return (int)ProductionPlanMaterialReservationStatus.Draft;

            if (totalReserved < totalRequested) return (int)ProductionPlanMaterialReservationStatus.PartiallyReserved;

            if (details.Count > 0 && details.All(x => x.ReservedQty >= x.RequestedQty))
            {
                return (int)ProductionPlanMaterialReservationStatus.Reserved;
            }

            return (int)ProductionPlanMaterialReservationStatus.PartiallyReserved;
        }

        private static ProductionPlanMaterialReservationDto MapToDto(Entities.ProductionPlanMaterialReservation reservation, List<Entities.ProductionPlanMaterialReservationDetail> details)
        {
            return new ProductionPlanMaterialReservationDto
            {
                Id = reservation.Id,
                ReservationNo = reservation.ReservationNo,
                CalculationGroupId = reservation.CalculationGroupId,
                Status = reservation.Status,

                TotalRequestedQty = details.Sum(x => x.RequestedQty),
                TotalReservedQty = details.Sum(x => x.ReservedQty),
                TotalReleasedQty = details.Sum(x => x.ReleasedQty),

                Details = details.Select(x =>
                    new ProductionPlanMaterialReservationDetailDto
                    {
                        Id = x.Id,
                        ProductionPlanMaterialId = x.ProductionPlanMaterialId,
                        InventoryReservationId = x.InventoryReservationId ?? 0,
                        ProductId = x.ProductId,
                        WarehouseId = x.WarehouseId,
                        InventoryLotId = x.InventoryLotId,
                        RequestedQty = x.RequestedQty,
                        ReservedQty = x.ReservedQty,
                        ReleasedQty = x.ReleasedQty,
                        Status = x.Status
                    }).ToList()
            };
        }

        private static string GenerateReservationNo()
        {
            return $"PMR-{DateTime.Now:yyyyMMddHHmmssfff}";
        }
    }

    public class ProductionPlanMaterialReservationDetailService : IProductionPlanMaterialReservationDetailService
    {
        private readonly IRepository<Entities.ProductionPlanMaterialReservationDetail> _repository;
        private readonly IMapper _mapper;

        public ProductionPlanMaterialReservationDetailService(
            IRepository<Entities.ProductionPlanMaterialReservationDetail> repository,
            IMapper mapper)
        {
            _repository = repository;
            _mapper = mapper;
        }

        public async Task<Result<ProductionPlanMaterialReservationDetailDto>> CreateAsync(ProductionPlanMaterialReservationDetailRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionPlanMaterialReservationDetail>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionPlanMaterialReservationDetailDto>.Success(_mapper.Map<ProductionPlanMaterialReservationDetailDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production plan material reservation detail {id} was not found.");
        }

        public async Task<List<ProductionPlanMaterialReservationDetailDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionPlanMaterialReservationDetailDto>>(await _repository.GetAll(ct));
        public async Task<ProductionPlanMaterialReservationDetailDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionPlanMaterialReservationDetailDto>(entity);
        }

        public async Task<Result<ProductionPlanMaterialReservationDetailDto>> UpdateAsync(ulong id, ProductionPlanMaterialReservationDetailRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionPlanMaterialReservationDetailDto>.Failure($"Production plan material reservation detail {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionPlanMaterialReservationDetailDto>.Success(_mapper.Map<ProductionPlanMaterialReservationDetailDto>(entity));
        }
    }
}
