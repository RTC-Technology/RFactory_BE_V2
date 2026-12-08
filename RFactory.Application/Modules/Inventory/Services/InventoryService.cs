using AutoMapper;
using Dapper;
using Microsoft.Extensions.Configuration;
using MySqlConnector;
using RFactory.Application.Modules.GoodsReceipt.DTOs;
using RFactory.Application.Modules.Inventory.DTOs;
using RFactory.Application.Modules.Product.DTOs;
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
namespace RFactory.Application.Modules.Inventory.Services;

public class InventoryService : IInventoryService
{
    private readonly IRepository<Entities.Inventory> _repository;
    private readonly IMapper _mapper;
    private readonly IProcedureExecutor _proc;

    public InventoryService(IRepository<Entities.Inventory> repository, IMapper mapper, IProcedureExecutor proc)
    {
        _repository = repository;
        _mapper = mapper;
        _proc = proc;
    }

    public async Task<Result<InventoryDto>> CreateAsync(CreateInventoryRequest request, CancellationToken ct = default)
    {
        var entity = _mapper.Map<Entities.Inventory>(request);
        await _repository.Add(entity, ct);
        return Result<InventoryDto>.Success(_mapper.Map<InventoryDto>(entity));
    }


    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var deleted = await _repository.DeleteById(id, ct);
        return deleted ? Result.Success() : Result.Failure($"Inventory {id} was not found.");
    }

    /// <summary>Lines of one receipt, or every line when <paramref name="receiptId"/> is null.</summary>
    public async Task<List<InventoryDto>> GetAllAsync(CancellationToken ct = default)
    //=> _mapper.Map<List<InventoryDto>>(await _repository.GetAll(ct));
    {
        var param = new { };
        var entities = await _proc.QueryAsync<InventoryDto>("spGetInventory", param);
        return entities;
    }


    public async Task<InventoryDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<InventoryDto>(entity);
    }

    public async Task<Result<InventoryDto>> UpdateAsync(ulong id, UpdateInventoryRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<InventoryDto>.Failure($"Inventory {id} was not found.");
        }

        _mapper.Map(request, entity);
        await _repository.Update(entity, ct);
        return Result<InventoryDto>.Success(_mapper.Map<InventoryDto>(entity));
    }
}


public class InventoryTransactionService : IInventoryTransactionService
{
    private readonly IRepository<Entities.InventoryTransaction> _repository;
    private readonly IMapper _mapper;
    private readonly IProcedureExecutor _proc;

    public InventoryTransactionService(IRepository<Entities.InventoryTransaction> repository, IMapper mapper, IProcedureExecutor proc)
    {
        _repository = repository;
        _mapper = mapper;
        _proc = proc;
    }

    public async Task<Result<InventoryTransactionDto>> CreateAsync(CreateInventoryTransactionRequest request, CancellationToken ct = default)
    {
        var entity = _mapper.Map<Entities.InventoryTransaction>(request);
        await _repository.Add(entity, ct);
        return Result<InventoryTransactionDto>.Success(_mapper.Map<InventoryTransactionDto>(entity));
    }


    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var deleted = await _repository.DeleteById(id, ct);
        return deleted ? Result.Success() : Result.Failure($"Inventory transaction {id} was not found.");
    }

    /// <summary>Lines of one receipt, or every line when <paramref name="receiptId"/> is null.</summary>
    public async Task<List<InventoryTransactionDto>> GetAllAsync(CancellationToken ct = default)
    => _mapper.Map<List<InventoryTransactionDto>>(await _repository.GetAll(ct));



    public async Task<InventoryTransactionDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<InventoryTransactionDto>(entity);
    }

    public async Task<Result<InventoryTransactionDto>> UpdateAsync(ulong id, UpdateInventoryTransactionRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<InventoryTransactionDto>.Failure($"Inventory transaction {id} was not found.");
        }

        _mapper.Map(request, entity);
        await _repository.Update(entity, ct);
        return Result<InventoryTransactionDto>.Success(_mapper.Map<InventoryTransactionDto>(entity));
    }

    public List<InventoryTransaction> BuildTransactionChanges(IEnumerable<CreateInventoryTransactionRequest> oldLines, IEnumerable<CreateInventoryTransactionRequest> newLines, Func<CreateInventoryTransactionRequest, InventoryTransactionActionType, InventoryTransaction> createTransaction, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var oldById = oldLines.ToDictionary(x => x.Id);
        var newList = newLines.ToList();

        var transactions = new List<InventoryTransaction>();

        // REMOVE
        foreach (var oldLine in oldById.Values)
        {
            ct.ThrowIfCancellationRequested();

            if (!newList.Any(x => x.Id == oldLine.Id))
            {
                transactions.Add(createTransaction(oldLine, InventoryTransactionActionType.Remove));
            }
        }

        // UPDATE / REPLACE
        foreach (var newLine in newList.Where(x => x.Id != 0))
        {
            ct.ThrowIfCancellationRequested();

            if (!oldById.TryGetValue(newLine.Id, out var oldLine)) continue;

            // Product hoặc Warehouse thay đổi
            if (oldLine.ProductId != newLine.ProductId || oldLine.WarehouseId != newLine.WarehouseId)
            {
                transactions.Add(createTransaction(oldLine, InventoryTransactionActionType.Remove));
                transactions.Add(createTransaction(newLine, InventoryTransactionActionType.Add));
                continue;
            }

            // Cùng Product + Warehouse nhưng thông tin line thay đổi
            if (oldLine.WarehouseLocationId != newLine.WarehouseLocationId ||
                oldLine.Quantity != newLine.Quantity ||
                oldLine.UnitId != newLine.UnitId
                )
            {
                transactions.Add(createTransaction(newLine, InventoryTransactionActionType.Update));
            }
        }

        // ADD
        foreach (var newLine in newList.Where(x => x.Id == 0))
        {
            ct.ThrowIfCancellationRequested();
            transactions.Add(createTransaction(newLine, InventoryTransactionActionType.Add));
        }

        return transactions;
    }
}
public class InventoryReservationService : IInventoryReservationService
{
    private readonly IRepository<Entities.InventoryReservation> _repository;
    private readonly IMapper _mapper;
    private readonly IProcedureExecutor _proc;
    private readonly IConfiguration _configuration;

    public InventoryReservationService(
        IRepository<Entities.InventoryReservation> repository,
        IMapper mapper,
        IProcedureExecutor proc,
        IConfiguration configuration)
    {
        _repository = repository;
        _mapper = mapper;
        _proc = proc;
        _configuration = configuration;
    }

    public async Task<Result<InventoryReservationDto>> CreateAsync(InventoryReservationRequest request, CancellationToken ct = default)
    {
        var entity = _mapper.Map<Entities.InventoryReservation>(request);
        await _repository.Add(entity, ct);
        return Result<InventoryReservationDto>.Success(_mapper.Map<InventoryReservationDto>(entity));
    }

    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var deleted = await _repository.DeleteById(id, ct);
        return deleted ? Result.Success() : Result.Failure($"Inventory reservation {id} was not found.");
    }

    /// <summary>Lines of one receipt, or every line when <paramref name="receiptId"/> is null.</summary>
    public async Task<List<InventoryReservationDto>> GetAllAsync(CancellationToken ct = default)
    => _mapper.Map<List<InventoryReservationDto>>(await _repository.GetAll(ct));



    public async Task<InventoryReservationDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<InventoryReservationDto>(entity);
    }

    public async Task<decimal> ReleaseAtomicAsync(ulong inventoryReservationId, decimal quantity, CancellationToken ct = default)
    {
        if (inventoryReservationId == 0) throw new InvalidOperationException("InventoryReservationId không hợp lệ.");

        if (quantity <= 0) throw new InvalidOperationException("Số lượng nhả phải lớn hơn 0.");

        var connectionString = _configuration.GetConnectionString("RFactoryConnection")
            ?? throw new InvalidOperationException("Connection string 'RFactoryConnection' not found.");

        await using var connection = new MySqlConnection(connectionString);

        await connection.OpenAsync(ct);

        await using var transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);

        try
        {
            // ==========================================
            // 1. Khóa Inventory Reservation
            // ==========================================

            const string reservationSql = """
                SELECT
                    Id,
                    InventoryLotId,
                    Quantity,
                    Status
                FROM inventory_reservation
                WHERE Id = @ReservationId
                  AND IsDeleted = 0
                FOR UPDATE;
                """;

            var reservation =
                await connection.QuerySingleOrDefaultAsync<
                    InventoryReservationReleaseInfo>(
                    new CommandDefinition(
                        reservationSql,
                        new
                        {
                            ReservationId = inventoryReservationId
                        },
                        transaction,
                        cancellationToken: ct));

            if (reservation == null)
            {
                throw new InvalidOperationException("Không tìm thấy Inventory Reservation.");
            }

            if (!string.Equals(reservation.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Inventory Reservation không ở trạng thái Active.");
            }

            if (reservation.Quantity <= 0)
            {
                throw new InvalidOperationException("Reservation không còn số lượng đang giữ.");
            }

            if (quantity > reservation.Quantity)
            {
                throw new InvalidOperationException($"Số lượng nhả ({quantity}) vượt quá " + $"số lượng đang giữ ({reservation.Quantity}).");
            }

            // ==========================================
            // 2. Khóa Inventory
            // ==========================================

            const string inventorySql = """
                SELECT
                    Id,
                    ReservedQuantity,
                    AvailableQuantity
                FROM inventory
                WHERE Id = @InventoryLotId
                FOR UPDATE;
                """;

            var inventory =
                await connection.QuerySingleOrDefaultAsync<
                    InventoryReleaseStockInfo>(
                    new CommandDefinition(
                        inventorySql,
                        new
                        {
                            InventoryLotId = reservation.InventoryLotId
                        },
                        transaction,
                        cancellationToken: ct));

            //if (inventory == null)
            //{
            //    throw new InvalidOperationException("Không tìm thấy dòng tồn kho tương ứng.");
            //}

            //if (inventory.ReservedQuantity < quantity)
            //{
            //    throw new InvalidOperationException("ReservedQuantity không đủ để nhả hàng.");
            //}

            // ==========================================
            // 3. Cập nhật Inventory Reservation
            // ==========================================

            var remainingReservationQty = reservation.Quantity - quantity;

            var newStatus = remainingReservationQty == 0 ? INVENTORY_RESERVATION_STATUS.RELEASED.ToString() : INVENTORY_RESERVATION_STATUS.ACTIVE.ToString();

            const string updateReservationSql = """
                UPDATE inventory_reservation
                SET
                    Quantity = @RemainingQuantity,
                    Status = @Status,
                    UpdatedDate = CURRENT_TIMESTAMP
                WHERE Id = @ReservationId
                  AND Status = 'Active'
                  AND IsDeleted = 0;
                """;

            var reservationAffected =
                await connection.ExecuteAsync(
                    new CommandDefinition(
                        updateReservationSql,
                        new
                        {
                            RemainingQuantity = remainingReservationQty,
                            Status = newStatus,
                            ReservationId = inventoryReservationId
                        },
                        transaction,
                        cancellationToken: ct));

            if (reservationAffected != 1)
            {
                throw new InvalidOperationException("Không thể cập nhật Inventory Reservation.");
            }

            // ==========================================
            // 4. Cập nhật Inventory
            // ==========================================

            //const string updateInventorySql = """
            //    UPDATE inventory
            //    SET
            //        ReservedQuantity = ReservedQuantity - @Quantity,
            //        AvailableQuantity = AvailableQuantity + @Quantity,
            //        UpdatedDate = CURRENT_TIMESTAMP
            //    WHERE Id = @InventoryLotId
            //      AND ReservedQuantity >= @Quantity;
            //    """;

            //var inventoryAffected =
            //    await connection.ExecuteAsync(
            //        new CommandDefinition(
            //            updateInventorySql,
            //            new
            //            {
            //                Quantity = quantity,
            //                InventoryLotId = reservation.InventoryLotId
            //            },
            //            transaction,
            //            cancellationToken: ct));

            //if (inventoryAffected != 1)
            //{
            //    throw new InvalidOperationException("Không thể cập nhật số lượng tồn kho.");
            //}

            // ==========================================
            // 5. Commit
            // ==========================================

            await transaction.CommitAsync(ct);

            return quantity;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }

    }

    public async Task<Result<decimal>> ReleaseReservationAsync(ulong inventoryReservationId, decimal quantity, CancellationToken ct = default)
    {
        try
        {
            if (inventoryReservationId == 0)
            {
                return Result<decimal>.Failure("InventoryReservationId không hợp lệ.");
            }

            if (quantity <= 0)
            {
                return Result<decimal>.Failure("Số lượng nhả phải lớn hơn 0.");
            }

            // Repository tự xử lý transaction và khóa dữ liệu.
            var releasedQty = await ReleaseAtomicAsync(inventoryReservationId, quantity, ct);

            if (releasedQty <= 0)
            {
                return Result<decimal>.Failure("Không có số lượng nào được nhả.");
            }

            return Result<decimal>.Success(releasedQty);
        }
        catch (InvalidOperationException ex)
        {
            return Result<decimal>.Failure(ex.Message);
        }
        catch (Exception ex)
        {
            return Result<decimal>.Failure($"Lỗi khi nhả tồn kho: {ex.Message}");
        }

    }

    public async Task<Result<InventoryReservationDto>> UpdateAsync(ulong id, InventoryReservationRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<InventoryReservationDto>.Failure($"Inventory reservation {id} was not found.");
        }

        _mapper.Map(request, entity);
        await _repository.Update(entity, ct);
        return Result<InventoryReservationDto>.Success(_mapper.Map<InventoryReservationDto>(entity));
    }


}