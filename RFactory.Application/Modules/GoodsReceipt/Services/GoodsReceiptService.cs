using AutoMapper;
using RFactory.Application.Modules.GoodsIssue.DTOs;
using RFactory.Application.Modules.GoodsReceipt.DTOs;
using RFactory.Application.Modules.Inventory.DTOs;
using RFactory.Application.Modules.Inventory.Services;
using RFactory.Application.Modules.PurchaseOrder.DTOs;
using RFactory.Infrastructure.Entities;
using RFactory.Infrastructure.Persistence;
using RFactory.Shared.Results;
using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.GoodsReceipt.Services;

/// <summary>
/// A goods receipt is only meaningful together with its lines, so every write here covers
/// both and runs inside one transaction: a failed line must not leave a receipt behind.
/// </summary>
public class GoodsReceiptService : IGoodsReceiptService
{
    private readonly IRepository<Entities.GoodsReceipt> _goodsReceipt;
    private readonly IRepository<Entities.GoodsReceiptDetail> _goodsReceiptDetail;
    private readonly IRepository<Entities.Inventory> _inventory;
    private readonly IRepository<Entities.InventoryTransaction> _transaction;
    private readonly IInventoryTransactionService _transactionService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IQcWarehouseGateService _qcGate;

    public GoodsReceiptService(
        IRepository<Entities.GoodsReceipt> goodsReceipt,
        IRepository<Entities.GoodsReceiptDetail> goodsReceiptDetail,
        IRepository<Entities.Inventory> inventory,
        IRepository<Entities.InventoryTransaction> transaction,
        IInventoryTransactionService transactionService,
    IUnitOfWork unitOfWork,
        IMapper mapper,
        IQcWarehouseGateService qcGate)
    {
        _goodsReceipt = goodsReceipt;
        _goodsReceiptDetail = goodsReceiptDetail;
        _inventory = inventory;
        _transaction = transaction;
        _transactionService = transactionService;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _qcGate = qcGate;
    }

    /// <summary>GoodsReceipt.ReceiptType = 2: Nhập kho thành phẩm từ sản xuất.</summary>
    private const int ProductionReceiptType = 2;


    public async Task<Result<GoodsReceiptDto>> CreateAsync(CreateGoodsReceiptRequest request, CancellationToken ct = default)
    {
        var existing = await _goodsReceipt.FirstOrDefault(t => t.ReceiptNo == request.ReceiptNo, ct);
        if (existing is not null)
        {
            return Result<GoodsReceiptDto>.Failure($"Goods Receipt '{request.ReceiptNo}' already exists.");
        }

        var entity = _mapper.Map<Entities.GoodsReceipt>(request);
        var lines = request.GoodsReceiptDetails ?? new List<GoodsReceiptLineRequest>();

        // KTCL trước nhập kho (Guide #8): Phiếu nhập kho thành phẩm chỉ được lưu khi
        // Lệnh sản xuất đã "Đồng ý nhập kho" và số lượng nhập không vượt số lượng đã kiểm tra đạt.
        //
        // Việc kiểm tra nằm TRONG transaction và bắt đầu bằng khoá dòng Lệnh sản xuất: đọc số lượng
        // đã nhập ở ngoài transaction thì hai người lập phiếu cùng lúc cho một lệnh đều thấy số cũ
        // và cùng lọt qua cổng. Lệnh sản xuất được quy đổi trước khi mở transaction để câu lệnh khoá
        // là câu lệnh đầu tiên bên trong nó (xem LockProductionOrderAsync).
        var productionOrderId = request.ReceiptType == ProductionReceiptType
            ? await _qcGate.ResolveProductionOrderIdAsync(request.ReferenceType, request.ReferenceId, ct)
            : null;

        return await _unitOfWork.ExecuteAsync(async token =>
        {
            if (request.ReceiptType == ProductionReceiptType)
            {
                // Trước khi tin vào phép so sánh tổng: xem FindNegativeQuantityLine.
                var negativeLine = FindNegativeQuantityLine(lines);
                if (negativeLine is not null)
                {
                    return Result<GoodsReceiptDto>.Failure(negativeLine);
                }

                await _qcGate.LockProductionOrderAsync(productionOrderId, token);

                var gate = await _qcGate.ValidateProductionReceiptForReferenceAsync(
                    request.ReferenceType, request.ReferenceId, lines.Sum(l => l.Quantity), null, token);
                if (!gate.Succeeded)
                {
                    return Result<GoodsReceiptDto>.Failure(gate.Error!);
                }
            }

            // Two saves rather than one: the lines need the id the database generates for
            // the receipt, which is only known once the receipt is in.
            await _goodsReceipt.Add(entity, token);
            await _goodsReceiptDetail.AddRange(lines.Select(line => ToLineEntity(line, entity.Id)).ToList(), token);

            //Add inventory
            var inventories = await AddInventoryAsync(lines, token);
            if (inventories.Count > 0) await _inventory.AddRange(inventories, token);

            //Add inventory transaction
            var newTransactionLines = lines.Select(x => new CreateInventoryTransactionRequest
            {
                Id = x.Id,
                ProductId = (long)x.ProductId,
                WarehouseId = (long)entity.WarehouseId,
                WarehouseLocationId = (long)(x.LocationId ?? 0),
                Quantity = x.Quantity,
                UnitId = (long)(x.DefaultUnitId ?? 0)
            }).ToList();
            var transactionChanges = _transactionService.BuildTransactionChanges([], newTransactionLines, (line, action) => ToTransactionEntity(line, action, entity));
            if (transactionChanges.Count > 0) await _transaction.AddRange(transactionChanges, token);


            return Result<GoodsReceiptDto>.Success(_mapper.Map<GoodsReceiptDto>(entity));
        }, ct);
    }

    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _goodsReceipt.GetById(id, ct);
        if (entity is null)
        {
            return Result.Failure($"Goods Receipt {id} was not found.");
        }

        var receiptId = (long)id;
        var lines = await _goodsReceiptDetail.Where(p => p.GoodsReceiptId == receiptId, ct);

        // The lines belong to this receipt and nothing else, so they go with it instead of
        // blocking the delete — deleting is soft on both, and the pair moves together.
        return await _unitOfWork.ExecuteAsync<Result>(async token =>
        {
            await _goodsReceiptDetail.DeleteRange(lines, token);
            await _goodsReceipt.Delete(entity, token);

            //Add inventory transaction
            var oldLines = lines.Select(x => new CreateInventoryTransactionRequest
            {
                Id = x.Id,
                ProductId = x.ProductId,
                WarehouseId = entity.WarehouseId,
                WarehouseLocationId = x.LocationId,
                Quantity = x.Quantity,
                UnitId = (long)(x.DefaultUnitId ?? 0)
            }).ToList();


            var transactionChanges = _transactionService.BuildTransactionChanges(oldLines, [], (line, action) => ToTransactionEntity(line, action, entity));
            if (transactionChanges.Count > 0) await _transaction.AddRange(transactionChanges, token);

            return Result.Success();
        }, ct);
    }

    public async Task<List<GoodsReceiptDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<GoodsReceiptDto>>(await _goodsReceipt.GetAll(ct));

    public Task<Result<GoodsReceiptQcPrefillDto>> BuildFromQcAsync(ulong inspectionExecutionId, CancellationToken ct = default)
        => _qcGate.BuildPrefillAsync(inspectionExecutionId, ct);

    public async Task<GoodsReceiptDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _goodsReceipt.GetById(id, ct);
        return entity is null ? null : _mapper.Map<GoodsReceiptDto>(entity);
    }

    public async Task<Result<GoodsReceiptDto>> UpdateAsync(ulong id, GoodsReceiptRequest request, CancellationToken ct = default)
    {
        var entity = await _goodsReceipt.GetById(id, ct);
        if (entity is null)
        {
            return Result<GoodsReceiptDto>.Failure($"Goods Receipt {id} was not found.");
        }

        var existing = await _goodsReceipt.FirstOrDefault(
            t => t.Id != id && t.ReceiptNo == request.ReceiptNo, ct);
        if (existing is not null)
        {
            return Result<GoodsReceiptDto>.Failure($"Goods Receipt '{request.ReceiptNo}' already exists.");
        }

        var receiptId = (long)id;
        var stored = await _goodsReceiptDetail.Where(l => l.GoodsReceiptId == receiptId, ct);

        var lines = request.GoodsReceiptDetails;
        var keptIds = (lines ?? new List<GoodsReceiptLineRequest>())
            .Where(line => line.Id != 0)
            .Select(line => line.Id)
            .ToHashSet();

        // The list replaces the whole set, so an id from another receipt would be edited
        // here and dropped from where it belongs. Reject the payload instead.
        var foreign = keptIds.Where(lineId => stored.All(s => s.Id != lineId)).ToList();
        if (foreign.Count > 0)
        {
            return Result<GoodsReceiptDto>.Failure($"Line(s) {string.Join(", ", foreign)} do not belong to Goods Receipt {id}.");
        }

        var oldReceipt = new Entities.GoodsReceipt
        {
            Id = entity.Id,
            ReceiptNo = entity.ReceiptNo,
            WarehouseId = entity.WarehouseId
        };

        // KTCL trước nhập kho (Guide #8): chặn cả khi sửa phiếu nhập kho thành phẩm,
        // bỏ qua chính phiếu đang sửa khi cộng dồn số lượng đã nhập trước đó.
        //
        // Như ở CreateAsync: kiểm tra bên trong transaction, mở đầu bằng khoá dòng Lệnh sản xuất để
        // hai phiếu sửa/lập đồng thời cho cùng một lệnh không cùng tính trên số liệu cũ.
        //
        // Payload thiếu ReceiptType/ReferenceType/ReferenceId thì giữ nguyên giá trị đang lưu.
        // ReferenceId là thứ cổng dùng để cộng dồn số lượng đã nhập của Lệnh sản xuất, nên xoá trắng
        // nó — hoặc để ReceiptType về 0 nên phiếu thôi là phiếu thành phẩm — sẽ khiến chính phiếu này
        // không còn được tính, và lệnh đó lại nhập kho vượt số lượng đã kiểm tra thêm một lần nữa.
        var receiptType = request.ReceiptType == 0 ? entity.ReceiptType : request.ReceiptType;
        var referenceType = request.ReferenceType ?? entity.ReferenceType;
        // Request dùng ulong? còn entity giữ long?: quy về một kiểu trước khi trộn hai nguồn.
        var storedReferenceId = entity.ReferenceId is > 0 ? (ulong)entity.ReferenceId.Value : (ulong?)null;
        var referenceId = request.ReferenceId is > 0 ? request.ReferenceId : storedReferenceId;

        // Bản FE cũ lập phiếu thành phẩm với ReferenceType = 'InspectionExecution' và ReferenceId là
        // Phiếu kiểm tra. Bản mới chuẩn hoá nhãn thành 'ProductionOrder' nhưng vẫn gửi lại đúng id đó,
        // nên nếu chỉ nhãn đổi mà id giữ nguyên thì phải giữ nhãn cũ: đổi sang 'ProductionOrder' sẽ
        // biến id Phiếu kiểm tra thành id Lệnh sản xuất và cổng đối chiếu nhầm lệnh.
        if (referenceId is not null
            && referenceId == storedReferenceId
            && QcWarehouseGateService.IsInspectionExecutionReference(entity.ReferenceType)
            && !QcWarehouseGateService.IsInspectionExecutionReference(referenceType))
        {
            referenceType = entity.ReferenceType;
        }

        var productionOrderId = receiptType == ProductionReceiptType
            ? await _qcGate.ResolveProductionOrderIdAsync(referenceType, referenceId, ct)
            : null;

        return await _unitOfWork.ExecuteAsync(async token =>
        {
            if (receiptType == ProductionReceiptType)
            {
                // Trước khi tin vào phép so sánh tổng: xem FindNegativeQuantityLine.
                var negativeLine = FindNegativeQuantityLine(lines);
                if (negativeLine is not null)
                {
                    return Result<GoodsReceiptDto>.Failure(negativeLine);
                }

                await _qcGate.LockProductionOrderAsync(productionOrderId, token);

                var gate = await _qcGate.ValidateProductionReceiptForReferenceAsync(
                    referenceType, referenceId,
                    (lines ?? new List<GoodsReceiptLineRequest>()).Sum(l => l.Quantity), id, token);
                if (!gate.Succeeded)
                {
                    return Result<GoodsReceiptDto>.Failure(gate.Error!);
                }
            }

            _mapper.Map(request, entity);

            // AutoMapper vừa ghi null/0 đè lên những trường payload không gửi; trả lại giá trị đã lưu
            // để phiếu không bị cắt khỏi Lệnh sản xuất chỉ vì một lần sửa riêng phần đầu phiếu.
            entity.ReceiptType = receiptType;
            entity.ReferenceType = referenceType;
            entity.ReferenceId = referenceId is null ? null : (long)referenceId.Value;

            await _goodsReceipt.Update(entity, token);

            // A null list means the caller is editing the header only; an empty one means
            // the receipt really has no lines left.
            if (lines is not null)
            {

                var newLines = lines.ToList();
                var oldLines = stored.Select(x => new CreateInventoryTransactionRequest
                {
                    Id = x.Id,
                    ProductId = x.ProductId,
                    WarehouseId = oldReceipt.WarehouseId,
                    WarehouseLocationId = x.LocationId,
                    Quantity = x.Quantity,
                    UnitId = x.UnitId
                }).ToList();

                var newTransactionLines = lines.Select(x => new CreateInventoryTransactionRequest
                {
                    Id = x.Id,
                    ProductId = (long)(x.ProductId),
                    WarehouseId = (long)(entity.WarehouseId),
                    WarehouseLocationId = (long)(x.LocationId ?? 0),
                    Quantity = x.Quantity,
                    UnitId = (long)(x.DefaultUnitId ?? 0)
                }).ToList();

                var transactionChanges = _transactionService.BuildTransactionChanges(oldLines, newTransactionLines, (line, action) => ToTransactionEntity(line, action, entity));


                await _goodsReceiptDetail.DeleteRange(
                    stored.Where(s => !keptIds.Contains(s.Id)).ToList(), token);

                foreach (var line in lines.Where(l => l.Id != 0))
                {
                    var target = stored.First(s => s.Id == line.Id);
                    _mapper.Map(line, target);
                    // Quantity là nguồn duy nhất; số lượng nhận chỉ là bản sao (xem ToLineEntity).
                    MirrorReceivedQuantity(target);
                    await _goodsReceiptDetail.Update(target, token);
                }

                await _goodsReceiptDetail.AddRange(
                    lines.Where(l => l.Id == 0).Select(line => ToLineEntity(line, id)).ToList(), token);

                //Add inventory
                var inventories = await AddInventoryAsync(lines, token);
                if (inventories.Count > 0) await _inventory.AddRange(inventories, token);

                //Add inventory transaction
                if (transactionChanges.Count > 0) await _transaction.AddRange(transactionChanges, token);

            }

            return Result<GoodsReceiptDto>.Success(_mapper.Map<GoodsReceiptDto>(entity));
        }, ct);
    }

    private Entities.GoodsReceiptDetail ToLineEntity(GoodsReceiptLineRequest line, ulong receiptId)
    {
        var entity = _mapper.Map<Entities.GoodsReceiptDetail>(line);
        entity.GoodsReceiptId = (long)receiptId;
        MirrorReceivedQuantity(entity);
        return entity;
    }

    /// <summary>
    /// "Số lượng nhận" (ReceivedQty) luôn bằng "Số lượng" (Quantity) đã nhập kho.
    /// <para>
    /// Cổng KTCL, tồn kho và quy đổi đơn vị đều tính trên Quantity, còn lưới nhập liệu lại cho sửa
    /// ReceivedQty — hai con số khác nhau nghĩa là phiếu có thể ghi nhận 40 nhưng chỉ nhập kho 10 mà
    /// vẫn qua cổng. Giữ Quantity là nguồn duy nhất, ReceivedQty chỉ là bản sao để in/hiển thị.
    /// </para>
    /// </summary>
    private static void MirrorReceivedQuantity(Entities.GoodsReceiptDetail detail)
        => detail.ReceivedQty = detail.Quantity;

    /// <summary>
    /// Cổng KTCL so TỔNG số lượng của phiếu với số lượng được phép nhập, nên một dòng âm có thể bù
    /// cho một dòng vượt: [500, -400] cộng lại vừa 100 trong khi 500 thực sự vào kho. Không có dòng
    /// âm thì tổng không thể nhỏ hơn dòng lớn nhất, và phép so sánh của cổng mới đúng là chặn được
    /// từng dòng. Lưới nhập liệu đã chặn sẵn (`[min]="0"`), đây là chốt cho client gọi thẳng API.
    /// </summary>
    private static string? FindNegativeQuantityLine(List<GoodsReceiptLineRequest>? lines)
    {
        if (lines is null) return null;

        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index].Quantity < 0)
            {
                return $"Số lượng nhập kho của dòng {index + 1} không được âm ({lines[index].Quantity:#,0.####}).";
            }
        }

        return null;
    }

    private Entities.Inventory ToInventoryEntity(GoodsReceiptLineRequest line)
    {
        var entity = new Entities.Inventory
        {
            ProductId = (long)line.ProductId,
            LocationId = (long)(line.LocationId ?? 0),
            //LotNo = line.LotNo,
            //SerialNo = line.SerialNo,
            //Quantity = line.Quantity,
            //ReservedQuantity = 0,
            //AvailableQuantity = 0,
            UnitId = (long)(line.DefaultUnitId ?? 0),
            LastTransactionDate = DateTime.Now
        };

        return entity;
    }


    private async Task<List<Entities.Inventory>> AddInventoryAsync(List<GoodsReceiptLineRequest> lines, CancellationToken ct = default)
    {
        var inventories = new List<Entities.Inventory>();

        foreach (var line in lines)
        {
            var locationId = (long)(line.LocationId ?? 0);

            var existing = await _inventory.FirstOrDefault(x => x.ProductId == (long)line.ProductId && x.LocationId == locationId, ct);

            if (existing is null)
            {
                inventories.Add(ToInventoryEntity(line));
            }
        }

        return inventories;
    }

    private Entities.InventoryTransaction ToTransactionEntity(CreateInventoryTransactionRequest line, InventoryTransactionActionType action, Entities.GoodsReceipt entity)
    {
        return new Entities.InventoryTransaction
        {
            TransactionNo = entity.ReceiptNo,
            TransactionType = (int)InventoryTransactionType.Receipt,
            ReferenceType = (int)InventoryReferenceType.GoodsReceipt,
            ReferenceId = (long)entity.Id,

            ProductId = line.ProductId,
            WarehouseId = line.WarehouseId,
            WarehouseLocationId = line.WarehouseLocationId,
            Quantity = line.Quantity,
            UnitId = line.UnitId,

            ActionType = (int)action,
            TransactionDate = DateTime.UtcNow
        };
    }

    public async Task<Result<GoodsReceiptDto>> ApprovedAsync(ulong id, GoodsReceiptRequest request, CancellationToken ct = default)
    {
        var entity = await _goodsReceipt.GetById(id, ct);
        if (entity is null)
        {
            return Result<GoodsReceiptDto>.Failure($"Goods receipt {id} was not found.");
        }

        _mapper.Map(request, entity);
        await _goodsReceipt.Update(entity, ct);
        return Result<GoodsReceiptDto>.Success(_mapper.Map<GoodsReceiptDto>(entity));
    }
}
