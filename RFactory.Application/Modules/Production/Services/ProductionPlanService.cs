using AutoMapper;
using RFactory.Application.Modules.Inventory.DTOs;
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


                // BƯỚC 8: Chuyển calculation Completed cũ thành Superseded (chỉ query theo ids)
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
                var productId = (long)detail.ProductId;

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
                            .Where(x => x.Key.ProductId == (long)detail.ProductId)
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
}
