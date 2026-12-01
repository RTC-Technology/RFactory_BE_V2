using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AutoMapper;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using RFactory.Application.Modules.Quality.DTOs;
using RFactory.Infrastructure.Data;
using RFactory.Infrastructure.Entities;
using RFactory.Shared.Exceptions;

namespace RFactory.Application.Modules.Quality.Services;

public class QualityInspectionRequestService : IQualityInspectionRequestService
{
    private readonly RFactoryContext _context;
    private readonly IMapper _mapper;

    public QualityInspectionRequestService(RFactoryContext context, IMapper mapper)
    {
        _context = context;
        _mapper = mapper;
    }

    public async Task<List<QualityInspectionRequestDto>> GetAllAsync(
        QualityInspectionRequestFilterDto? filter = null,
        CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(filter, includeStatusFilter: true);
        var requests = await query
            .OrderByDescending(r => r.RequestDate)
            .ThenByDescending(r => r.Id)
            .ToListAsync(ct);

        if (requests.Count == 0)
        {
            return new List<QualityInspectionRequestDto>();
        }

        var requestIds = requests.Select(r => r.Id).ToList();
        var executions = await _context.InspectionExecutions
            .AsNoTracking()
            .Where(e => e.InspectionRequestId.HasValue && requestIds.Contains(e.InspectionRequestId.Value))
            .OrderByDescending(e => e.Id)
            .ToListAsync(ct);

        var execsByReq = executions
            .GroupBy(e => e.InspectionRequestId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        return requests.Select(req =>
        {
            execsByReq.TryGetValue(req.Id, out var linked);
            return MapToDto(req, linked ?? new List<InspectionExecution>());
        }).ToList();
    }

    public async Task<QualityInspectionRequestStatusCountsDto> GetStatusCountsAsync(
        QualityInspectionRequestFilterDto? filter = null,
        CancellationToken ct = default)
    {
        var query = BuildFilteredQuery(filter, includeStatusFilter: false);
        var grouped = await query
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var dict = grouped.ToDictionary(x => x.Status, x => x.Count);
        return new QualityInspectionRequestStatusCountsDto
        {
            All = grouped.Sum(x => x.Count),
            Pending = dict.GetValueOrDefault(1),
            InProgress = dict.GetValueOrDefault(2),
            Completed = dict.GetValueOrDefault(3),
            Cancelled = dict.GetValueOrDefault(4),
        };
    }

    public async Task<QualityInspectionRequestDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var req = await _context.QualityInspectionRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (req is null) return null;

        var executions = await _context.InspectionExecutions
            .AsNoTracking()
            .Where(e => e.InspectionRequestId == id)
            .OrderByDescending(e => e.Id)
            .ToListAsync(ct);

        return MapToDto(req, executions);
    }

    public async Task<string> GetNextRequestNoAsync(CancellationToken ct = default)
    {
        var existingCodes = await _context.QualityInspectionRequests
            .AsNoTracking()
            .Where(r => r.RequestNo.StartsWith("YCKT"))
            .Select(r => r.RequestNo)
            .ToListAsync(ct);

        var maxNum = 0;
        foreach (var code in existingCodes)
        {
            var match = Regex.Match(code, @"^YCKT(\d+)$", RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var num) && num > maxNum)
            {
                maxNum = num;
            }
        }

        return $"YCKT{(maxNum + 1):D5}";
    }

    public async Task<QualityInspectionRequestDto> CreateAsync(
        QualityInspectionRequestSaveRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        ValidateSaveRequest(request);

        var requestNo = string.IsNullOrWhiteSpace(request.RequestNo)
            ? await GetNextRequestNoAsync(ct)
            : request.RequestNo.Trim();

        var exists = await _context.QualityInspectionRequests
            .AnyAsync(r => r.RequestNo == requestNo, ct);
        if (exists)
        {
            throw new BusinessException($"Số phiếu yêu cầu '{requestNo}' đã tồn tại.", 409);
        }

        var entity = _mapper.Map<QualityInspectionRequest>(request);
        entity.RequestNo = requestNo;
        entity.RequestDate = request.RequestDate == default ? DateTime.Today : request.RequestDate.Date;
        entity.InspectionDueDate = request.InspectionDueDate == default ? entity.RequestDate : request.InspectionDueDate.Date;
        entity.Status = request.Status is >= 1 and <= 4 ? request.Status : 1;
        entity.Priority = request.Priority is >= 1 and <= 3 ? request.Priority : 2;
        entity.CreatedBy = currentUser;

        await EnrichAndComputeQuantitiesAsync(entity, request, ct);

        await _context.QualityInspectionRequests.AddAsync(entity, ct);
        await _context.SaveChangesAsync(ct);

        return MapToDto(entity, new List<InspectionExecution>());
    }

    public async Task<QualityInspectionRequestDto> UpdateAsync(
        ulong id,
        QualityInspectionRequestSaveRequest request,
        string currentUser,
        CancellationToken ct = default)
    {
        ValidateSaveRequest(request);

        var entity = await _context.QualityInspectionRequests
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException($"Không tìm thấy yêu cầu kiểm tra chất lượng #{id}");

        var requestNo = string.IsNullOrWhiteSpace(request.RequestNo)
            ? entity.RequestNo
            : request.RequestNo.Trim();

        var clash = await _context.QualityInspectionRequests
            .AnyAsync(r => r.Id != id && r.RequestNo == requestNo, ct);
        if (clash)
        {
            throw new BusinessException($"Số phiếu yêu cầu '{requestNo}' đã tồn tại.", 409);
        }

        _mapper.Map(request, entity);
        entity.RequestNo = requestNo;
        entity.RequestDate = request.RequestDate == default ? entity.RequestDate : request.RequestDate.Date;
        entity.InspectionDueDate = request.InspectionDueDate == default ? entity.InspectionDueDate : request.InspectionDueDate.Date;
        entity.Status = request.Status is >= 1 and <= 4 ? request.Status : entity.Status;
        entity.Priority = request.Priority is >= 1 and <= 3 ? request.Priority : entity.Priority;
        entity.UpdatedBy = currentUser;

        await EnrichAndComputeQuantitiesAsync(entity, request, ct);
        await _context.SaveChangesAsync(ct);

        var executions = await _context.InspectionExecutions
            .AsNoTracking()
            .Where(e => e.InspectionRequestId == id)
            .OrderByDescending(e => e.Id)
            .ToListAsync(ct);

        return MapToDto(entity, executions);
    }

    public async Task<bool> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _context.QualityInspectionRequests
            .FirstOrDefaultAsync(r => r.Id == id, ct);

        if (entity is null) return false;

        var hasActiveExecutions = await _context.InspectionExecutions
            .AnyAsync(e => e.InspectionRequestId == id && e.Status != 6, ct);
        if (hasActiveExecutions)
        {
            throw new BusinessException(
                "Không thể xóa yêu cầu đã có phiếu kiểm tra chất lượng đang hiệu lực. Vui lòng hủy phiếu kiểm tra trước.",
                400);
        }

        _context.QualityInspectionRequests.Remove(entity);
        await _context.SaveChangesAsync(ct);
        return true;
    }

    public async Task<QualityInspectionRequestDto> ChangeStatusAsync(
        ulong id,
        int status,
        string currentUser,
        CancellationToken ct = default)
    {
        if (status is < 1 or > 4)
        {
            throw new BusinessException("Trạng thái yêu cầu kiểm tra không hợp lệ (1-4).", 400);
        }

        var entity = await _context.QualityInspectionRequests
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException($"Không tìm thấy yêu cầu kiểm tra chất lượng #{id}");

        entity.Status = status;
        entity.UpdatedBy = currentUser;
        await _context.SaveChangesAsync(ct);

        var executions = await _context.InspectionExecutions
            .AsNoTracking()
            .Where(e => e.InspectionRequestId == id)
            .OrderByDescending(e => e.Id)
            .ToListAsync(ct);

        return MapToDto(entity, executions);
    }

    public async Task<CreateExecutionFromRequestResultDto> CreateExecutionAsync(
        ulong id,
        CreateExecutionFromInspectionRequestDto request,
        string currentUser,
        CancellationToken ct = default)
    {
        var qcRequest = await _context.QualityInspectionRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException($"Không tìm thấy yêu cầu kiểm tra chất lượng #{id}");

        if (qcRequest.Status == 4)
        {
            throw new BusinessException("Không thể lập phiếu kiểm tra từ yêu cầu đã hủy.", 400);
        }

        var existingExecutions = await _context.InspectionExecutions
            .AsNoTracking()
            .Where(e => e.InspectionRequestId == id && e.Status != 6)
            .ToListAsync(ct);

        if (!qcRequest.AllowMultipleExecutions && existingExecutions.Count > 0)
        {
            throw new BusinessException(
                $"Yêu cầu '{qcRequest.RequestNo}' không cho phép kiểm tra nhiều lần và đã có phiếu kiểm tra '{existingExecutions[0].ExecutionNo}'.",
                400);
        }

        var executionNo = string.IsNullOrWhiteSpace(request.ExecutionNo)
            ? await GenerateNextExecutionNoAsync(ct)
            : request.ExecutionNo.Trim();

        var codeExists = await _context.InspectionExecutions
            .AnyAsync(e => e.ExecutionNo == executionNo, ct);
        if (codeExists)
        {
            throw new BusinessException($"Phiếu kiểm tra '{executionNo}' đã tồn tại.", 409);
        }

        // Default InspectionType: IPQC (2) for Operation, FQC (4) for FinishedGood
        var defaultInspectionType = qcRequest.InspectionObject == 2 ? 2 : 4;
        var initialStatus = request.Status is >= 1 and <= 6 ? request.Status : 1;

        var execution = new InspectionExecution
        {
            ExecutionNo = executionNo,
            InspectionRequestId = qcRequest.Id,
            InspectionPlanId = request.InspectionPlanId,
            ProductId = qcRequest.ProductId,
            LotNo = string.IsNullOrWhiteSpace(request.LotNo) ? qcRequest.LotNo : request.LotNo.Trim(),
            SerialNo = request.SerialNo?.Trim(),
            ProductionOrderId = qcRequest.ProductionOrderId,
            ProductionOrderOperationId = qcRequest.ProductionOrderOperationId,
            InspectionType = request.InspectionType ?? defaultInspectionType,
            Status = initialStatus,
            SampleSize = request.SampleSize ?? qcRequest.RequestedQuantity,
            StartedAt = initialStatus >= 2 ? DateTime.Now : null,
            CompletedAt = initialStatus is 3 or 4 or 5 ? DateTime.Now : null,
            InspectorId = request.InspectorId ?? qcRequest.AssigneeId,
            Remark = string.IsNullOrWhiteSpace(request.Remark) ? qcRequest.Description : request.Remark.Trim(),
            CreatedBy = currentUser
        };

        await _context.InspectionExecutions.AddAsync(execution, ct);
        await _context.SaveChangesAsync(ct);

        // Seed empty InspectionResult lines if an InspectionPlan was chosen
        if (execution.InspectionPlanId.HasValue && execution.InspectionPlanId.Value > 0)
        {
            var planItems = await _context.InspectionItems
                .AsNoTracking()
                .Where(i => i.InspectionPlanId == execution.InspectionPlanId.Value)
                .OrderBy(i => i.SequenceNo)
                .ToListAsync(ct);

            if (planItems.Count > 0)
            {
                var resultRows = planItems.Select(item => new InspectionResult
                {
                    InspectionExecutionId = execution.Id,
                    InspectionItemId = item.Id,
                    Result = 1, // Pending
                    ActualValue = string.Empty,
                    InspectorId = execution.InspectorId,
                    CreatedBy = currentUser
                }).ToList();

                await _context.InspectionResults.AddRangeAsync(resultRows, ct);
                await _context.SaveChangesAsync(ct);
            }
        }

        var allExecutions = existingExecutions.Append(execution).ToList();
        var (suggestedStatus, reason) = EvaluateSuggestedStatus(qcRequest.Status, allExecutions);

        var execDto = _mapper.Map<InspectionExecutionDto>(execution);
        execDto.InspectionRequestNo = qcRequest.RequestNo;
        execDto.SuggestedRequestStatus = suggestedStatus;
        execDto.SuggestedRequestStatusReason = reason;

        return new CreateExecutionFromRequestResultDto
        {
            Execution = execDto,
            SuggestedRequestStatus = suggestedStatus,
            SuggestedStatusReason = reason
        };
    }

    /// <summary>
    /// Computes automatic status suggestion per AMIS QC workflow:
    /// - To "Đang thực hiện" (2): at least one execution is InProgress or Completed while request is Pending (1).
    /// - To "Đã hoàn thành" (3): at least one execution is Completed (3/4/5) and no execution is Pending (1) or InProgress (2).
    /// </summary>
    public static (int? SuggestedStatus, string? Reason) EvaluateSuggestedStatus(
        int currentRequestStatus,
        IReadOnlyCollection<InspectionExecution> executions)
    {
        if (currentRequestStatus == 4 || executions.Count == 0)
        {
            return (null, null);
        }

        var active = executions.Where(e => e.Status != 6).ToList();
        if (active.Count == 0)
        {
            return (null, null);
        }

        var hasCompleted = active.Any(e => e.Status is 3 or 4 or 5);
        var hasPendingOrInProgress = active.Any(e => e.Status is 1 or 2);
        var hasStartedOrCompleted = active.Any(e => e.Status is 2 or 3 or 4 or 5);

        if (hasCompleted && !hasPendingOrInProgress && currentRequestStatus != 3)
        {
            return (3, "Đã có phiếu kiểm tra hoàn thành và không còn phiếu nào đang chờ/đang kiểm tra. Chuyển yêu cầu sang 'Đã hoàn thành'?");
        }

        if (hasStartedOrCompleted && currentRequestStatus == 1)
        {
            return (2, "Đã có phiếu kiểm tra bắt đầu thực hiện hoặc hoàn thành. Chuyển yêu cầu sang 'Đang thực hiện'?");
        }

        return (null, null);
    }

    private IQueryable<QualityInspectionRequest> BuildFilteredQuery(
        QualityInspectionRequestFilterDto? filter,
        bool includeStatusFilter)
    {
        var query = _context.QualityInspectionRequests.AsNoTracking().AsQueryable();

        if (filter is null) return query;

        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var kw = filter.Keyword.Trim();
            query = query.Where(r =>
                EF.Functions.Like(r.RequestNo, $"%{kw}%") ||
                (r.ProductionOrderNo != null && EF.Functions.Like(r.ProductionOrderNo, $"%{kw}%")) ||
                (r.OutsourcingOrderNo != null && EF.Functions.Like(r.OutsourcingOrderNo, $"%{kw}%")) ||
                (r.ProductCode != null && EF.Functions.Like(r.ProductCode, $"%{kw}%")) ||
                (r.ProductName != null && EF.Functions.Like(r.ProductName, $"%{kw}%")) ||
                (r.LotNo != null && EF.Functions.Like(r.LotNo, $"%{kw}%")));
        }

        if (includeStatusFilter && filter.Status.HasValue && filter.Status.Value > 0)
        {
            query = query.Where(r => r.Status == filter.Status.Value);
        }

        if (filter.InspectionPurpose.HasValue && filter.InspectionPurpose.Value > 0)
        {
            query = query.Where(r => r.InspectionPurpose == filter.InspectionPurpose.Value);
        }

        if (filter.InspectionObject.HasValue && filter.InspectionObject.Value > 0)
        {
            query = query.Where(r => r.InspectionObject == filter.InspectionObject.Value);
        }

        if (filter.RequestingDepartmentId.HasValue && filter.RequestingDepartmentId.Value > 0)
        {
            query = query.Where(r => r.RequestingDepartmentId == filter.RequestingDepartmentId.Value);
        }

        if (filter.FromDate.HasValue)
        {
            var from = filter.FromDate.Value.Date;
            query = query.Where(r => r.RequestDate >= from);
        }

        if (filter.ToDate.HasValue)
        {
            var to = filter.ToDate.Value.Date;
            query = query.Where(r => r.RequestDate <= to);
        }

        return query;
    }

    private static void ValidateSaveRequest(QualityInspectionRequestSaveRequest request)
    {
        if (request.InspectionPurpose == 1)
        {
            if (!request.ProductionOrderId.HasValue || request.ProductionOrderId.Value == 0)
            {
                throw new BusinessException("Vui lòng chọn Lệnh sản xuất.", 400);
            }

            if (request.InspectionObject == 2 && (!request.ProductionOrderOperationId.HasValue || request.ProductionOrderOperationId.Value == 0))
            {
                throw new BusinessException("Vui lòng chọn Công đoạn cần kiểm tra.", 400);
            }
        }
        else if (request.InspectionPurpose == 2)
        {
            if (string.IsNullOrWhiteSpace(request.OutsourcingOrderNo))
            {
                throw new BusinessException("Vui lòng nhập hoặc chọn Đơn thuê gia công.", 400);
            }

            if (!request.ProductId.HasValue || request.ProductId.Value == 0)
            {
                throw new BusinessException("Vui lòng chọn Sản phẩm cần kiểm tra.", 400);
            }
        }
        else
        {
            throw new BusinessException("Mục đích kiểm tra không hợp lệ.", 400);
        }

        if (request.RequestedQuantity < 0)
        {
            throw new BusinessException("Số lượng yêu cầu kiểm tra không được âm.", 400);
        }
    }

    private async Task EnrichAndComputeQuantitiesAsync(
        QualityInspectionRequest entity,
        QualityInspectionRequestSaveRequest request,
        CancellationToken ct)
    {
        var refs = new List<string>(request.References ?? new List<string>());

        if (entity.InspectionPurpose == 1 && entity.ProductionOrderId.HasValue)
        {
            var po = await _context.ProductionOrders
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == entity.ProductionOrderId.Value, ct);
            if (po is not null)
            {
                entity.ProductionOrderNo ??= po.OrderNo;
                entity.ProductId ??= po.ProductId;
                entity.ProductionDeadline ??= po.PlannedEndDate;
                entity.LotNo ??= po.BatchNo;
                if (!entity.UnitId.HasValue && po.UnitId.HasValue)
                {
                    entity.UnitId = po.UnitId;
                }
                if (!string.IsNullOrWhiteSpace(po.OrderNo) && !refs.Contains(po.OrderNo))
                {
                    refs.Add(po.OrderNo);
                }
            }

            if (entity.InspectionObject == 2 && entity.ProductionOrderOperationId.HasValue)
            {
                var op = await _context.ProductionOrderOperations
                    .AsNoTracking()
                    .FirstOrDefaultAsync(o => o.Id == entity.ProductionOrderOperationId.Value, ct);
                if (op is not null && string.IsNullOrWhiteSpace(entity.OperationName))
                {
                    entity.OperationName = $"{op.OperationCode} · {op.OperationName}";
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(entity.StatisticTicketNo) && !refs.Contains(entity.StatisticTicketNo))
        {
            refs.Add(entity.StatisticTicketNo);
        }
        if (!string.IsNullOrWhiteSpace(entity.OutsourcingOrderNo) && !refs.Contains(entity.OutsourcingOrderNo))
        {
            refs.Add(entity.OutsourcingOrderNo);
        }

        if (entity.ProductId.HasValue && entity.ProductId.Value > 0)
        {
            var prod = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == entity.ProductId.Value, ct);
            if (prod is not null)
            {
                entity.ProductCode ??= prod.ProductCode;
                entity.ProductName ??= prod.ProductName;
                if (!entity.BaseUnitId.HasValue && prod.DefaultUnitId.HasValue)
                {
                    entity.BaseUnitId = (ulong)prod.DefaultUnitId.Value;
                }
                if (!entity.UnitId.HasValue && prod.DefaultUnitId.HasValue)
                {
                    entity.UnitId = (ulong)prod.DefaultUnitId.Value;
                }
            }
        }

        // Resolve unit names & UoM conversion
        var unitIds = new[] { entity.UnitId, entity.BaseUnitId }
            .Where(u => u.HasValue && u.Value > 0)
            .Select(u => u!.Value)
            .Distinct()
            .ToList();

        if (unitIds.Count > 0)
        {
            var unitMap = await _context.Units
                .AsNoTracking()
                .Where(u => unitIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.UnitName ?? u.Symbol ?? u.UnitCode, ct);

            if (entity.UnitId.HasValue && unitMap.TryGetValue(entity.UnitId.Value, out var uName))
            {
                entity.UnitName ??= uName;
            }
            if (entity.BaseUnitId.HasValue && unitMap.TryGetValue(entity.BaseUnitId.Value, out var buName))
            {
                entity.BaseUnitName ??= buName;
            }
        }

        if (entity.UnitId.HasValue && entity.BaseUnitId.HasValue)
        {
            if (entity.UnitId.Value == entity.BaseUnitId.Value)
            {
                entity.ConversionRate = 1m;
                entity.ConversionFormula = "*";
                entity.ConvertedQuantity = entity.RequestedQuantity;
            }
            else
            {
                var fromId = (long)entity.UnitId.Value;
                var toId = (long)entity.BaseUnitId.Value;
                var conv = await _context.UnitConversions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.FromUnitId == fromId && c.ToUnitId == toId && c.IsActive != false, ct);

                if (conv is not null)
                {
                    if (conv.FormulaType == 2 && conv.DivideValue is > 0)
                    {
                        entity.ConversionFormula = "/";
                        entity.ConversionRate = conv.DivideValue.Value;
                        entity.ConvertedQuantity = Math.Round(entity.RequestedQuantity / conv.DivideValue.Value, 4);
                    }
                    else if (conv.MultiplyValue is > 0)
                    {
                        entity.ConversionFormula = "*";
                        entity.ConversionRate = conv.MultiplyValue.Value;
                        entity.ConvertedQuantity = Math.Round(entity.RequestedQuantity * conv.MultiplyValue.Value, 4);
                    }
                }
                else
                {
                    entity.ConversionRate = request.ConversionRate is > 0 ? request.ConversionRate.Value : 1m;
                    entity.ConversionFormula = string.IsNullOrWhiteSpace(request.ConversionFormula) ? "*" : request.ConversionFormula.Trim();
                    entity.ConvertedQuantity = entity.ConversionFormula == "/" && entity.ConversionRate > 0
                        ? Math.Round(entity.RequestedQuantity / entity.ConversionRate, 4)
                        : Math.Round(entity.RequestedQuantity * entity.ConversionRate, 4);
                }
            }
        }
        else
        {
            entity.ConversionRate = request.ConversionRate ?? 1m;
            entity.ConversionFormula = request.ConversionFormula;
            entity.ConvertedQuantity = request.ConvertedQuantity ?? entity.RequestedQuantity;
        }

        // Resolve requester / department / assignee display names if omitted
        var empIds = new[] { entity.RequesterId, entity.AssigneeId }
            .Where(e => e.HasValue && e.Value > 0)
            .Select(e => e!.Value)
            .Distinct()
            .ToList();

        if (empIds.Count > 0)
        {
            var empMap = await _context.Employees
                .AsNoTracking()
                .Where(e => empIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id, e => e.FullName, ct);

            if (entity.RequesterId.HasValue && empMap.TryGetValue(entity.RequesterId.Value, out var reqName))
            {
                entity.RequesterName ??= reqName;
            }
            if (entity.AssigneeId.HasValue && empMap.TryGetValue(entity.AssigneeId.Value, out var assName))
            {
                entity.AssigneeName ??= assName;
            }
        }

        if (entity.RequestingDepartmentId.HasValue && string.IsNullOrWhiteSpace(entity.RequestingDepartmentName))
        {
            var dept = await _context.Departments
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.Id == entity.RequestingDepartmentId.Value, ct);
            if (dept is not null)
            {
                entity.RequestingDepartmentName = dept.DepartmentName;
            }
        }

        entity.ReferencesJson = refs.Count > 0
            ? JsonSerializer.Serialize(refs.Distinct().ToList())
            : null;
    }

    private async Task<string> GenerateNextExecutionNoAsync(CancellationToken ct)
    {
        var codes = await _context.InspectionExecutions
            .AsNoTracking()
            .Where(e => e.ExecutionNo.StartsWith("EXEC_"))
            .Select(e => e.ExecutionNo)
            .ToListAsync(ct);

        var max = 0;
        foreach (var c in codes)
        {
            var match = Regex.Match(c, @"^EXEC_(\d+)$", RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var num) && num > max)
            {
                max = num;
            }
        }

        return $"EXEC_{(max + 1):D2}";
    }

    private QualityInspectionRequestDto MapToDto(
        QualityInspectionRequest entity,
        List<InspectionExecution> executions)
    {
        var dto = _mapper.Map<QualityInspectionRequestDto>(entity);
        if (!string.IsNullOrWhiteSpace(entity.ReferencesJson))
        {
            try
            {
                dto.References = JsonSerializer.Deserialize<List<string>>(entity.ReferencesJson) ?? new List<string>();
            }
            catch
            {
                dto.References = new List<string>();
            }
        }

        dto.ExecutionCount = executions.Count;
        dto.ActiveExecutionCount = executions.Count(e => e.Status != 6);
        dto.CompletedExecutionCount = executions.Count(e => e.Status is 3 or 4 or 5);
        dto.Executions = _mapper.Map<List<LinkedInspectionExecutionSummaryDto>>(executions);

        var (suggested, reason) = EvaluateSuggestedStatus(entity.Status, executions);
        dto.SuggestedStatus = suggested;
        dto.SuggestedStatusReason = reason;

        return dto;
    }

    public async Task<byte[]> ExportExcelAsync(
        QualityInspectionRequestFilterDto? filter = null,
        CancellationToken ct = default)
    {
        var items = await GetAllAsync(filter, ct);
        using var wb = new XLWorkbook();
        AddRequestListSheets(wb, items);
        return QualityExcelExportHelper.ToBytes(wb);
    }

    public async Task<(byte[] Content, string RequestNo)> ExportDetailExcelAsync(
        ulong id,
        CancellationToken ct = default)
    {
        var item = await GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Không tìm thấy yêu cầu kiểm tra chất lượng #{id}");

        using var wb = new XLWorkbook();
        AddRequestListSheets(wb, new[] { item });
        return (QualityExcelExportHelper.ToBytes(wb), item.RequestNo);
    }

    private static void AddRequestListSheets(XLWorkbook wb, IReadOnlyList<QualityInspectionRequestDto> items)
    {
        var indexed = items.Select((x, i) => (Index: i + 1, Item: x)).ToList();

        var requestCols = new (string, Func<(int Index, QualityInspectionRequestDto Item), object?>, XLAlignmentHorizontalValues?)[]
        {
            ("STT", r => r.Index, XLAlignmentHorizontalValues.Center),
            ("Số phiếu YC", r => r.Item.RequestNo, null),
            ("Ngày yêu cầu", r => r.Item.RequestDate, XLAlignmentHorizontalValues.Center),
            ("Hạn kiểm tra", r => r.Item.InspectionDueDate, XLAlignmentHorizontalValues.Center),
            ("Mục đích kiểm tra", r => r.Item.InspectionPurposeName, null),
            ("Đối tượng kiểm tra", r => r.Item.InspectionObjectName, null),
            ("Công đoạn", r => r.Item.OperationName, null),
            ("Lệnh sản xuất", r => r.Item.ProductionOrderNo, null),
            ("Đơn thuê gia công", r => r.Item.OutsourcingOrderNo, null),
            ("Phiếu thống kê", r => r.Item.StatisticTicketNo, null),
            ("Mã sản phẩm", r => r.Item.ProductCode, null),
            ("Tên sản phẩm", r => r.Item.ProductName, null),
            ("Số lô", r => r.Item.LotNo, null),
            ("SL yêu cầu", r => r.Item.RequestedQuantity, XLAlignmentHorizontalValues.Right),
            ("ĐVT", r => r.Item.UnitName, XLAlignmentHorizontalValues.Center),
            ("SL theo ĐVT chính", r => r.Item.ConvertedQuantity, XLAlignmentHorizontalValues.Right),
            ("ĐVT chính", r => r.Item.BaseUnitName, XLAlignmentHorizontalValues.Center),
            ("Người yêu cầu", r => r.Item.RequesterName, null),
            ("Đơn vị yêu cầu", r => r.Item.RequestingDepartmentName, null),
            ("Người nhận YC", r => r.Item.AssigneeName, null),
            ("Ưu tiên", r => r.Item.PriorityName, XLAlignmentHorizontalValues.Center),
            ("Số phiếu KT", r => r.Item.ActiveExecutionCount, XLAlignmentHorizontalValues.Center),
            ("KT nhiều lần", r => r.Item.AllowMultipleExecutions, XLAlignmentHorizontalValues.Center),
            ("Trạng thái", r => r.Item.StatusName, XLAlignmentHorizontalValues.Center),
            ("Diễn giải", r => r.Item.Description, null),
        };

        QualityExcelExportHelper.AddTableSheet(wb, "Yêu cầu KTCL", requestCols, indexed);

        var linkedRows = items
            .SelectMany(r => r.Executions.Select(e => (RequestNo: r.RequestNo, Exec: e)))
            .ToList();

        var execCols = new (string, Func<(string RequestNo, LinkedInspectionExecutionSummaryDto Exec), object?>, XLAlignmentHorizontalValues?)[]
        {
            ("Số phiếu YC", x => x.RequestNo, null),
            ("Mã phiếu KT", x => x.Exec.ExecutionNo, null),
            ("Loại kiểm tra", x => InspectionTypeName(x.Exec.InspectionType), XLAlignmentHorizontalValues.Center),
            ("Số lô", x => x.Exec.LotNo, null),
            ("Cỡ mẫu", x => x.Exec.SampleSize, XLAlignmentHorizontalValues.Right),
            ("Bắt đầu", x => x.Exec.StartedAt, XLAlignmentHorizontalValues.Center),
            ("Hoàn thành", x => x.Exec.CompletedAt, XLAlignmentHorizontalValues.Center),
            ("Trạng thái", x => ExecutionStatusName(x.Exec.Status), XLAlignmentHorizontalValues.Center),
        };

        QualityExcelExportHelper.AddTableSheet(wb, "Phiếu KT liên kết", execCols, linkedRows);
    }

    private static string InspectionTypeName(int type) => type switch
    {
        1 => "IQC",
        2 => "IPQC",
        3 => "OQC",
        4 => "FQC",
        _ => type.ToString()
    };

    private static string ExecutionStatusName(int status) => status switch
    {
        1 => "Chờ thực hiện",
        2 => "Đang thực hiện",
        3 => "Đạt",
        4 => "Không đạt",
        5 => "Đạt một phần",
        6 => "Đã hủy",
        _ => status.ToString()
    };
}
