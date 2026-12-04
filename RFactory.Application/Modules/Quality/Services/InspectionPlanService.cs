using AutoMapper;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Quality.DTOs;
using RFactory.Infrastructure.Data;
using RFactory.Infrastructure.Persistence;
using RFactory.Shared.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.Quality.Services
{
    public class InspectionPlanService : IInspectionPlanService
    {
        private readonly IRepository<Entities.InspectionPlan> _repo;
        private readonly IRepository<Entities.InspectionItem> _item;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public InspectionPlanService(
            IRepository<Entities.InspectionPlan> repo,
            IRepository<Entities.InspectionItem> item,
            IRepository<Entities.QualitySpecificationProduct> product,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repo = repo;
            _item = item;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<InspectionPlanDto>> CreateAsync(InspectionPlanRequest request, CancellationToken ct = default)
        {
            var existing = await _repo.FirstOrDefault(t => t.PlanCode == request.PlanCode, ct);
            if (existing is not null)
            {
                return Result<InspectionPlanDto>.Failure($"Inspection plan '{request.PlanCode}' already exists.");
            }

            var entity = _mapper.Map<Entities.InspectionPlan>(request);
            var items = request.InspectionItems ?? new List<InspectionItemRequest>();

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Add(entity, token);

                // 2. Map + insert Details
                await _item.AddRange(items.Select(item => ToItemEntity(item, entity.Id)).ToList(), token);

                return Result<InspectionPlanDto>.Success(_mapper.Map<InspectionPlanDto>(entity));
            }, ct);
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result.Failure($"Quality specification {id} was not found.");
            }

            //var receiptId = (long)id;
            var items = await _item.Where(p => p.InspectionPlanId == id, ct);

            // The lines belong to this receipt and nothing else, so they go with it instead of
            // blocking the delete — deleting is soft on both, and the pair moves together.
            return await _unitOfWork.ExecuteAsync<Result>(async token =>
            {
                await _item.DeleteRange(items, token);

                await _repo.Delete(entity, token);
                return Result.Success();
            }, ct);
        }

        public async Task<List<InspectionPlanDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<InspectionPlanDto>>(await _repo.GetAll(ct));

        public async Task<InspectionPlanDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            return entity is null ? null : _mapper.Map<InspectionPlanDto>(entity);
        }

        public async Task<Result<InspectionPlanDto>> UpdateAsync(ulong id, InspectionPlanRequest request, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result<InspectionPlanDto>.Failure($"Inspection plan {id} was not found.");
            }

            var existing = await _repo.FirstOrDefault(t => t.Id != id && t.PlanCode == request.PlanCode, ct);
            if (existing is not null)
            {
                return Result<InspectionPlanDto>.Failure($"Inspection plan '{request.PlanCode}' already exists.");
            }

            //var receiptId = (long)id;
            var storedItems = await _item.Where(l => l.InspectionPlanId == id, ct);
            var items = request.InspectionItems;
            var keptItemIds = (items ?? new List<InspectionItemRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            // The list replaces the whole set, so an id from another receipt would be edited
            // here and dropped from where it belongs. Reject the payload instead.
            var foreignItems = keptItemIds.Where(lineId => storedItems.All(s => s.Id != lineId)).ToList();
            if (foreignItems.Count > 0)
            {
                return Result<InspectionPlanDto>.Failure($"Item(s) {string.Join(", ", foreignItems)} do not belong to Inspection plan {id}.");
            }


            _mapper.Map(request, entity);

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Update(entity, token);

                // A null list means the caller is editing the header only; an empty one means
                // the receipt really has no lines left.
                if (items is not null)
                {
                    await _item.DeleteRange(storedItems.Where(s => !keptItemIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in items.Where(l => l.Id != 0))
                    {
                        var target = storedItems.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _item.Update(target, token);
                    }

                    await _item.AddRange(items.Where(l => l.Id == 0).Select(line => ToItemEntity(line, id)).ToList(), token);
                }

                return Result<InspectionPlanDto>.Success(_mapper.Map<InspectionPlanDto>(entity));
            }, ct);
        }

        private Entities.InspectionItem ToItemEntity(InspectionItemRequest line, ulong id)
        {
            var entity = _mapper.Map<Entities.InspectionItem>(line);
            entity.InspectionPlanId = id;
            return entity;
        }
    }

    public class InspectionItemService : IInspectionItemService
    {
        private readonly IRepository<Entities.InspectionItem> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public InspectionItemService(
            IRepository<Entities.InspectionItem> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<InspectionItemDto>> CreateAsync(InspectionItemRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.InspectionItem>(request);
            await _repository.Add(entity, ct);
            return Result<InspectionItemDto>.Success(_mapper.Map<InspectionItemDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Inspection item {id} was not found.");
        }

        public async Task<List<InspectionItemDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<InspectionItemDto>>(await _repository.GetAll(ct));
        public async Task<InspectionItemDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<InspectionItemDto>(entity);
        }

        public async Task<Result<InspectionItemDto>> UpdateAsync(ulong id, InspectionItemRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<InspectionItemDto>.Failure($"Inspection item {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<InspectionItemDto>.Success(_mapper.Map<InspectionItemDto>(entity));
        }
    }

    public class InspectionExecutionService : IInspectionExecutionService
    {
        private readonly IRepository<Entities.InspectionExecution> _repo;
        private readonly IRepository<Entities.InspectionResult> _result;
        private readonly IRepository<Entities.QualityInspectionRequest> _requestRepo;
        private readonly RFactoryContext _context;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public InspectionExecutionService(
            IRepository<Entities.InspectionExecution> repo,
            IRepository<Entities.InspectionResult> result,
            IRepository<Entities.QualityInspectionRequest> requestRepo,
            RFactoryContext context,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repo = repo;
            _result = result;
            _requestRepo = requestRepo;
            _context = context;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<InspectionExecutionDto>> CreateAsync(InspectionExecutionRequest request, CancellationToken ct = default)
        {
            var existing = await _repo.FirstOrDefault(t => t.ExecutionNo == request.ExecutionNo, ct);
            if (existing is not null)
            {
                return Result<InspectionExecutionDto>.Failure($"Inspection execution '{request.ExecutionNo}' already exists.");
            }

            Entities.QualityInspectionRequest? qcRequest = null;
            if (request.InspectionRequestId.HasValue && request.InspectionRequestId.Value > 0)
            {
                qcRequest = await _requestRepo.GetById(request.InspectionRequestId.Value, ct);
                if (qcRequest is null)
                {
                    return Result<InspectionExecutionDto>.Failure($"Inspection request #{request.InspectionRequestId.Value} was not found.");
                }
                if (qcRequest.Status == 4)
                {
                    return Result<InspectionExecutionDto>.Failure($"Cannot create inspection execution for cancelled request '{qcRequest.RequestNo}'.");
                }
                if (!qcRequest.AllowMultipleExecutions)
                {
                    var activeExisting = await _repo.Where(
                        e => e.InspectionRequestId == qcRequest.Id && e.Status != 6,
                        ct);
                    if (activeExisting.Count > 0)
                    {
                        return Result<InspectionExecutionDto>.Failure(
                            $"Yêu cầu '{qcRequest.RequestNo}' không cho phép kiểm tra nhiều lần và đã có phiếu kiểm tra '{activeExisting[0].ExecutionNo}'.");
                    }
                }
            }

            var entity = _mapper.Map<Entities.InspectionExecution>(request);
            var result = request.InspectionResults ?? new List<InspectionResultRequest>();

            var saveResult = await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Add(entity, token);

                // 2. Map + insert Details
                await _result.AddRange(result.Select(r => ToResultEntity(r, entity.Id)).ToList(), token);

                return Result<InspectionExecutionDto>.Success(_mapper.Map<InspectionExecutionDto>(entity));
            }, ct);

            if (!saveResult.Succeeded || saveResult.Data is null) return saveResult;

            // KTCL trước nhập kho (Guide #8): đồng bộ lại Trạng thái KTCL của Lệnh sản xuất
            // sau khi thêm phiếu kiểm tra.
            await SyncProductionOrderQcStatusAsync(entity.ProductionOrderId, entity.CreatedBy, ct);

            if (qcRequest is not null)
            {
                await PopulateSuggestedStatusAsync(saveResult.Data, qcRequest, ct);
            }

            return saveResult;
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result.Failure($"Inspection execution {id} was not found.");
            }

            var productionOrderId = entity.ProductionOrderId;

            //var receiptId = (long)id;
            var items = await _result.Where(p => p.InspectionExecutionId == id, ct);
            // The lines belong to this receipt and nothing else, so they go with it instead of
            // blocking the delete — deleting is soft on both, and the pair moves together.
            var deleteResult = await _unitOfWork.ExecuteAsync<Result>(async token =>
            {
                await _result.DeleteRange(items, token);

                await _repo.Delete(entity, token);
                return Result.Success();
            }, ct);

            if (deleteResult.Succeeded)
            {
                // KTCL trước nhập kho (Guide #8): xóa phiếu kiểm tra có thể làm Lệnh sản xuất
                // quay lại trạng thái "Chưa kiểm tra".
                await SyncProductionOrderQcStatusAsync(productionOrderId, entity.UpdatedBy ?? entity.CreatedBy, ct);
            }

            return deleteResult;
        }

        public async Task<List<InspectionExecutionDto>> GetAllAsync(CancellationToken ct = default)
        {
            var executions = await _repo.GetAll(ct);
            var dtos = _mapper.Map<List<InspectionExecutionDto>>(executions);
            var reqIds = dtos
                .Where(d => d.InspectionRequestId.HasValue && d.InspectionRequestId.Value > 0)
                .Select(d => d.InspectionRequestId!.Value)
                .Distinct()
                .ToHashSet();

            if (reqIds.Count > 0)
            {
                var reqs = await _requestRepo.Where(r => reqIds.Contains(r.Id), ct);
                var reqMap = reqs.ToDictionary(r => r.Id, r => r.RequestNo);
                foreach (var dto in dtos)
                {
                    if (dto.InspectionRequestId.HasValue && reqMap.TryGetValue(dto.InspectionRequestId.Value, out var reqNo))
                    {
                        dto.InspectionRequestNo = reqNo;
                    }
                }
            }

            return dtos;
        }

        public async Task<InspectionExecutionDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null) return null;

            var dto = _mapper.Map<InspectionExecutionDto>(entity);
            if (entity.InspectionRequestId.HasValue && entity.InspectionRequestId.Value > 0)
            {
                var req = await _requestRepo.GetById(entity.InspectionRequestId.Value, ct);
                if (req is not null)
                {
                    dto.InspectionRequestNo = req.RequestNo;
                }
            }
            return dto;
        }

        public async Task<Result<InspectionExecutionDto>> UpdateAsync(ulong id, InspectionExecutionRequest request, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result<InspectionExecutionDto>.Failure($"Inspection execution {id} was not found.");
            }

            var existing = await _repo.FirstOrDefault(t => t.Id != id && t.ExecutionNo == request.ExecutionNo, ct);
            if (existing is not null)
            {
                return Result<InspectionExecutionDto>.Failure($"Inspection execution '{request.ExecutionNo}' already exists.");
            }

            //var receiptId = (long)id;
            var storedItems = await _result.Where(l => l.InspectionExecutionId == id, ct);
            var items = request.InspectionResults;
            var keptItemIds = (items ?? new List<InspectionResultRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            // The list replaces the whole set, so an id from another receipt would be edited
            // here and dropped from where it belongs. Reject the payload instead.
            var foreignItems = keptItemIds.Where(lineId => storedItems.All(s => s.Id != lineId)).ToList();
            if (foreignItems.Count > 0)
            {
                return Result<InspectionExecutionDto>.Failure($"Result(s) {string.Join(", ", foreignItems)} do not belong to Inspection execution {id}.");
            }


            _mapper.Map(request, entity);

            var updateResult = await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Update(entity, token);

                // A null list means the caller is editing the header only; an empty one means
                // the receipt really has no lines left.
                if (items is not null)
                {
                    await _result.DeleteRange(storedItems.Where(s => !keptItemIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in items.Where(l => l.Id != 0))
                    {
                        var target = storedItems.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _result.Update(target, token);
                    }

                    await _result.AddRange(items.Where(l => l.Id == 0).Select(line => ToResultEntity(line, id)).ToList(), token);
                }

                return Result<InspectionExecutionDto>.Success(_mapper.Map<InspectionExecutionDto>(entity));
            }, ct);

            if (!updateResult.Succeeded || updateResult.Data is null) return updateResult;

            // KTCL trước nhập kho (Guide #8): đồng bộ lại Trạng thái KTCL của Lệnh sản xuất
            // sau khi sửa phiếu kiểm tra (kết quả / Đồng ý nhập kho / SL kiểm tra thay đổi).
            await SyncProductionOrderQcStatusAsync(entity.ProductionOrderId, entity.UpdatedBy ?? entity.CreatedBy, ct);

            if (entity.InspectionRequestId.HasValue && entity.InspectionRequestId.Value > 0)
            {
                var qcRequest = await _requestRepo.GetById(entity.InspectionRequestId.Value, ct);
                if (qcRequest is not null)
                {
                    await PopulateSuggestedStatusAsync(updateResult.Data, qcRequest, ct);
                }
            }

            return updateResult;
        }

        private async Task PopulateSuggestedStatusAsync(
            InspectionExecutionDto dto,
            Entities.QualityInspectionRequest qcRequest,
            CancellationToken ct)
        {
            dto.InspectionRequestNo = qcRequest.RequestNo;
            var linkedExecutions = await _repo.Where(e => e.InspectionRequestId == qcRequest.Id, ct);
            var (suggested, reason) = QualityInspectionRequestService.EvaluateSuggestedStatus(qcRequest.Status, linkedExecutions);
            dto.SuggestedRequestStatus = suggested;
            dto.SuggestedRequestStatusReason = reason;
        }

        /// <summary>
        /// Đồng bộ Trạng thái KTCL của Lệnh sản xuất theo quy tắc trong Thiết lập hệ thống
        /// (<c>QC.ProductionStatusRule</c>) sau mỗi lần thêm/sửa/xóa phiếu kiểm tra (Guide #8).
        /// Không làm hỏng thao tác chính khi lệnh sản xuất không còn tồn tại.
        /// </summary>
        private async Task SyncProductionOrderQcStatusAsync(ulong? productionOrderId, string? actor, CancellationToken ct)
        {
            if (productionOrderId is null || productionOrderId.Value == 0) return;

            await ProductionQcStatusSync.SyncAsync(_context, productionOrderId.Value, actor, ct);
        }

        public async Task<byte[]> ExportExcelAsync(ulong? inspectionPlanId = null, ulong? executionId = null, CancellationToken ct = default)
        {
            var execQuery = _context.InspectionExecutions.AsNoTracking().AsQueryable();
            if (inspectionPlanId.HasValue && inspectionPlanId.Value > 0)
            {
                execQuery = execQuery.Where(e => e.InspectionPlanId == inspectionPlanId.Value);
            }
            if (executionId.HasValue && executionId.Value > 0)
            {
                execQuery = execQuery.Where(e => e.Id == executionId.Value);
            }

            var executions = await execQuery.OrderByDescending(e => e.Id).ToListAsync(ct);
            var execIds = executions.Select(e => e.Id).ToList();

            var results = execIds.Count > 0
                ? await _context.InspectionResults.AsNoTracking()
                    .Where(r => execIds.Contains(r.InspectionExecutionId))
                    .OrderBy(r => r.InspectionExecutionId)
                    .ThenBy(r => r.Id)
                    .ToListAsync(ct)
                : new List<Entities.InspectionResult>();

            var reqIds = executions.Where(e => e.InspectionRequestId.HasValue).Select(e => e.InspectionRequestId!.Value).Distinct().ToList();
            var planIds = executions.Where(e => e.InspectionPlanId.HasValue).Select(e => e.InspectionPlanId!.Value).Distinct().ToList();
            var prodIds = executions.Where(e => e.ProductId.HasValue).Select(e => e.ProductId!.Value).Distinct().ToList();
            var poIds = executions.Where(e => e.ProductionOrderId.HasValue).Select(e => e.ProductionOrderId!.Value).Distinct().ToList();
            var empIds = executions.Where(e => e.InspectorId.HasValue).Select(e => e.InspectorId!.Value)
                .Concat(results.Where(r => r.InspectorId.HasValue).Select(r => r.InspectorId!.Value))
                .Distinct().ToList();
            var itemIds = results.Select(r => r.InspectionItemId).Distinct().ToList();
            var defectIds = results.Where(r => r.DefectId.HasValue).Select(r => (ulong)r.DefectId!.Value).Distinct().ToList();

            var reqMap = reqIds.Count > 0
                ? await _context.QualityInspectionRequests.AsNoTracking().Where(r => reqIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.RequestNo, ct)
                : new Dictionary<ulong, string>();
            var planMap = planIds.Count > 0
                ? await _context.InspectionPlans.AsNoTracking().Where(p => planIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => $"{p.PlanCode} - {p.PlanName}", ct)
                : new Dictionary<ulong, string>();
            var prodMap = prodIds.Count > 0
                ? await _context.Products.AsNoTracking().Where(p => prodIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => (p.ProductCode, p.ProductName), ct)
                : new Dictionary<ulong, (string ProductCode, string ProductName)>();
            var poMap = poIds.Count > 0
                ? await _context.ProductionOrders.AsNoTracking().Where(p => poIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.OrderNo, ct)
                : new Dictionary<ulong, string>();
            var empMap = empIds.Count > 0
                ? await _context.Employees.AsNoTracking().Where(e => empIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => $"{e.EmployeeCode} - {e.FullName}", ct)
                : new Dictionary<ulong, string>();
            var itemMap = itemIds.Count > 0
                ? await _context.InspectionItems.AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => $"{i.SequenceNo}. {i.InspectionMethod}", ct)
                : new Dictionary<ulong, string>();
            var defectMap = defectIds.Count > 0
                ? await _context.Defects.AsNoTracking().Where(d => defectIds.Contains(d.Id)).ToDictionaryAsync(d => (long)d.Id, d => $"{d.DefectCode} - {d.DefectName}", ct)
                : new Dictionary<long, string>();
            var execNoMap = executions.ToDictionary(e => e.Id, e => e.ExecutionNo);

            using var wb = new XLWorkbook();

            var indexedExecs = executions.Select((e, i) => (Index: i + 1, Exec: e)).ToList();
            var execCols = new (string, Func<(int Index, Entities.InspectionExecution Exec), object?>, XLAlignmentHorizontalValues?)[]
            {
                ("STT", x => x.Index, XLAlignmentHorizontalValues.Center),
                ("Mã phiếu KT", x => x.Exec.ExecutionNo, null),
                ("Yêu cầu KT", x => x.Exec.InspectionRequestId.HasValue && reqMap.TryGetValue(x.Exec.InspectionRequestId.Value, out var rn) ? rn : null, null),
                ("Kế hoạch KT", x => x.Exec.InspectionPlanId.HasValue && planMap.TryGetValue(x.Exec.InspectionPlanId.Value, out var pn) ? pn : null, null),
                ("Lệnh sản xuất", x => x.Exec.ProductionOrderId.HasValue && poMap.TryGetValue(x.Exec.ProductionOrderId.Value, out var po) ? po : null, null),
                ("Mã sản phẩm", x => x.Exec.ProductId.HasValue && prodMap.TryGetValue(x.Exec.ProductId.Value, out var pr) ? pr.ProductCode : null, null),
                ("Tên sản phẩm", x => x.Exec.ProductId.HasValue && prodMap.TryGetValue(x.Exec.ProductId.Value, out var pr) ? pr.ProductName : null, null),
                ("Số lô", x => x.Exec.LotNo, null),
                ("Số serial", x => x.Exec.SerialNo, null),
                ("Loại KT", x => x.Exec.InspectionType switch { 1 => "IQC", 2 => "IPQC", 3 => "OQC", 4 => "FQC", _ => x.Exec.InspectionType.ToString() }, XLAlignmentHorizontalValues.Center),
                ("Cỡ mẫu", x => x.Exec.SampleSize, XLAlignmentHorizontalValues.Right),
                ("Bắt đầu", x => x.Exec.StartedAt, XLAlignmentHorizontalValues.Center),
                ("Hoàn thành", x => x.Exec.CompletedAt, XLAlignmentHorizontalValues.Center),
                ("Người kiểm tra", x => x.Exec.InspectorId.HasValue && empMap.TryGetValue(x.Exec.InspectorId.Value, out var emp) ? emp : null, null),
                ("Trạng thái", x => x.Exec.Status switch { 1 => "Chờ thực hiện", 2 => "Đang thực hiện", 3 => "Đạt", 4 => "Không đạt", 5 => "Đạt một phần", 6 => "Đã hủy", _ => x.Exec.Status.ToString() }, XLAlignmentHorizontalValues.Center),
                ("Ghi chú", x => x.Exec.Remark, null),
            };
            QualityExcelExportHelper.AddTableSheet(wb, "Phiếu kiểm tra", execCols, indexedExecs);

            var resultCols = new (string, Func<Entities.InspectionResult, object?>, XLAlignmentHorizontalValues?)[]
            {
                ("Mã phiếu KT", r => execNoMap.TryGetValue(r.InspectionExecutionId, out var en) ? en : r.InspectionExecutionId.ToString(), null),
                ("Chỉ tiêu / Phương pháp KT", r => itemMap.TryGetValue(r.InspectionItemId, out var im) ? im : r.InspectionItemId.ToString(), null),
                ("Số mẫu", r => r.SampleNo, XLAlignmentHorizontalValues.Center),
                ("Giá trị thực tế", r => r.ActualValue, null),
                ("Giá trị số", r => r.NumericValue, XLAlignmentHorizontalValues.Right),
                ("Giá trị chữ", r => r.TextValue, null),
                ("Kết quả", r => r.Result switch { 1 => "Chờ đánh giá", 2 => "Đạt", 3 => "Không đạt", 4 => "Không áp dụng", _ => r.Result.ToString() }, XLAlignmentHorizontalValues.Center),
                ("Lỗi", r => r.DefectId.HasValue && defectMap.TryGetValue(r.DefectId.Value, out var df) ? df : null, null),
                ("Thời gian KT", r => r.InspectionTime, XLAlignmentHorizontalValues.Center),
                ("Người kiểm tra", r => r.InspectorId.HasValue && empMap.TryGetValue(r.InspectorId.Value, out var emp) ? emp : null, null),
                ("Ghi chú", r => r.Remark, null),
            };
            QualityExcelExportHelper.AddTableSheet(wb, "Kết quả kiểm tra", resultCols, results);

            return QualityExcelExportHelper.ToBytes(wb);
        }
        private Entities.InspectionResult ToResultEntity(InspectionResultRequest line, ulong id)
        {
            var entity = _mapper.Map<Entities.InspectionResult>(line);
            entity.InspectionExecutionId = id;
            return entity;
        }
    }

    public class InspectionResultService : IInspectionResultService
    {
        private readonly IRepository<Entities.InspectionResult> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public InspectionResultService(
            IRepository<Entities.InspectionResult> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<InspectionResultDto>> CreateAsync(InspectionResultRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.InspectionResult>(request);
            await _repository.Add(entity, ct);
            return Result<InspectionResultDto>.Success(_mapper.Map<InspectionResultDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Inspection result {id} was not found.");
        }

        public async Task<List<InspectionResultDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<InspectionResultDto>>(await _repository.GetAll(ct));
        public async Task<InspectionResultDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<InspectionResultDto>(entity);
        }

        public async Task<Result<InspectionResultDto>> UpdateAsync(ulong id, InspectionResultRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<InspectionResultDto>.Failure($"Inspection result {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<InspectionResultDto>.Success(_mapper.Map<InspectionResultDto>(entity));
        }
    }
}
