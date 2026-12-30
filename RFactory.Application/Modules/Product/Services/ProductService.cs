using AutoMapper;
using RFactory.Application.Modules.MasterData.DTOs;
using RFactory.Application.Modules.Product.DTOs;
using RFactory.Application.Modules.PurchaseOrder.DTOs;
using RFactory.Infrastructure.Entities;
using RFactory.Infrastructure.Persistence;
using RFactory.Shared.Results;
using System.Linq;
using static RFactory.Shared.Constants.PermissionCodes;
using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.Product.Services;

public class ProductTypeService : IProductTypeService
{
    private readonly IRepository<Entities.ProductType> _repository;
    private readonly IRepository<Entities.Product> _products;
    private readonly IMapper _mapper;

    public ProductTypeService(
        IRepository<Entities.ProductType> repository,
        IRepository<Entities.Product> products,
        IMapper mapper)
    {
        _repository = repository;
        _products = products;
        _mapper = mapper;
    }

    public async Task<List<ProductTypeDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<ProductTypeDto>>(await _repository.GetAll(ct));

    public async Task<ProductTypeDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<ProductTypeDto>(entity);
    }

    public async Task<Result<ProductTypeDto>> CreateAsync(CreateProductTypeRequest request, CancellationToken ct = default)
    {
        var existing = await _repository.FirstOrDefault(t => t.ProductTypeCode == request.ProductTypeCode, ct);
        if (existing is not null)
        {
            return Result<ProductTypeDto>.Failure($"Product type code '{request.ProductTypeCode}' already exists.");
        }

        var entity = _mapper.Map<Entities.ProductType>(request);
        await _repository.Add(entity, ct);
        return Result<ProductTypeDto>.Success(_mapper.Map<ProductTypeDto>(entity));
    }

    public async Task<Result<ProductTypeDto>> UpdateAsync(ulong id, UpdateProductTypeRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<ProductTypeDto>.Failure($"Product type {id} was not found.");
        }

        var existing = await _repository.FirstOrDefault(
            t => t.Id != id && t.ProductTypeCode == request.ProductTypeCode, ct);
        if (existing is not null)
        {
            return Result<ProductTypeDto>.Failure($"Product type code '{request.ProductTypeCode}' already exists.");
        }

        _mapper.Map(request, entity);
        await _repository.Update(entity, ct);
        return Result<ProductTypeDto>.Success(_mapper.Map<ProductTypeDto>(entity));
    }

    /// <summary>
    /// Refuses while products still reference the type. Delete is a non-cascading soft
    /// delete, so those products would keep a ProductTypeId that no longer reads.
    /// </summary>
    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result.Failure($"Product type {id} was not found.");
        }

        var typeId = (long)id;
        var inUse = await _products.Where(p => p.ProductTypeId == typeId, ct);
        if (inUse.Count > 0)
        {
            return Result.Failure($"Product type {id} is still used by {inUse.Count} product(s).");
        }

        await _repository.Delete(entity, ct);
        return Result.Success();
    }
}

public class ProductGroupService : IProductGroupService
{
    private readonly IRepository<Entities.ProductGroup> _repository;
    private readonly IRepository<Entities.Product> _products;
    private readonly IMapper _mapper;

    public ProductGroupService(
        IRepository<Entities.ProductGroup> repository,
        IRepository<Entities.Product> products,
        IMapper mapper)
    {
        _repository = repository;
        _products = products;
        _mapper = mapper;
    }

    public async Task<List<ProductGroupDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<ProductGroupDto>>(await _repository.GetAll(ct));

    public async Task<ProductGroupDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<ProductGroupDto>(entity);
    }

    public async Task<Result<ProductGroupDto>> CreateAsync(ProductGroupRequest request, CancellationToken ct = default)
    {
        var existing = await _repository.FirstOrDefault(p => p.GroupNo == request.GroupNo, ct);
        if (existing is not null)
        {
            return Result<ProductGroupDto>.Failure($"Group no '{request.GroupNo}' already exists.");
        }

        var entity = _mapper.Map<Entities.ProductGroup>(request);
        await _repository.Add(entity, ct);
        return Result<ProductGroupDto>.Success(_mapper.Map<ProductGroupDto>(entity));
    }

    public async Task<Result<ProductGroupDto>> UpdateAsync(ulong id, ProductGroupRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<ProductGroupDto>.Failure($"Product {id} was not found.");
        }

        var existing = await _repository.FirstOrDefault(p => p.Id != id && p.GroupNo == request.GroupNo, ct);
        if (existing is not null)
        {
            return Result<ProductGroupDto>.Failure($"Group no '{request.GroupNo}' already exists.");
        }

        _mapper.Map(request, entity);
        await _repository.Update(entity, ct);
        return Result<ProductGroupDto>.Success(_mapper.Map<ProductGroupDto>(entity));
    }

    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result.Failure($"Product group {id} was not found.");
        }

        var inUse = await _products.Where(p => p.ProductGroupId == (long)id, ct);
        if (inUse.Count > 0)
        {
            return Result.Failure($"Product group {id} is still used by {inUse.Count} product(s).");
        }

        await _repository.Delete(entity, ct);
        return Result.Success();
    }
}

public class ProductService : IProductService
{
    private readonly IRepository<Entities.Product> _repository;

    private readonly IRepository<Entities.Bom> _boms;
    private readonly IRepository<Entities.BomDetail> _bomDetails;
    private readonly IRepository<Entities.BomProduct> _bomProducts;

    private readonly IRepository<Entities.Routing> _routing;
    private readonly IRepository<Entities.RoutingOperation> _routingOp;
    private readonly IRepository<Entities.RoutingProduct> _routingProducts;
    private readonly IRepository<Entities.Machine> _machines;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public ProductService(
        IRepository<Entities.Product> repository,
        IRepository<Entities.Bom> boms,
        IRepository<Entities.BomDetail> bomDetails,
        IRepository<Entities.BomProduct> bomProducts,
        IRepository<Entities.Routing> routing,
        IRepository<Entities.RoutingOperation> routingOp,
        IRepository<Entities.RoutingProduct> routingProducts,
        IRepository<Entities.Machine> machines,
        IUnitOfWork unitOfWork,
        IMapper mapper)
    {
        _repository = repository;
        _boms = boms;
        _bomDetails = bomDetails;
        _bomProducts = bomProducts;

        _routing = routing;
        _routingOp = routingOp;
        _routingProducts = routingProducts;
        _machines = machines;

        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<List<ProductDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<ProductDto>>(await _repository.GetAll(ct));

    public async Task<ProductDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<ProductDto>(entity);
    }

    public async Task<Result<ProductDto>> CreateAsync(ProductRequest request, CancellationToken ct = default)
    {
        var existing = await _repository.FirstOrDefault(t => t.ProductCode == request.ProductCode, ct);
        if (existing is not null)
        {
            return Result<ProductDto>.Failure($"Product code '{request.ProductCode}' already exists.");
        }

        var routingRequests = request.Routings ?? new List<RoutingRequest>();
        var machineCheck = await ValidateRoutingMachinesAsync(routingRequests, ct);
        if (!machineCheck.Succeeded)
        {
            return Result<ProductDto>.Failure(machineCheck.Error!);
        }

        var entity = _mapper.Map<Entities.Product>(request);

        var bomRequests = request.Boms ?? new List<BomRequest>();

        return await _unitOfWork.ExecuteAsync(async token =>
        {
            // Two saves rather than one: the lines need the id the database generates for
            // the receipt, which is only known once the receipt is in.
            await _repository.Add(entity, token);

            // 2. Map + insert bom
            foreach (var r in bomRequests)
            {
                r.ProductId = (long)entity.Id;

                var bom = _mapper.Map<Entities.Bom>(r);
                var bomLines = r.BomDetails ?? new List<BomDetailRequest>();

                bom.ProductId = (long)entity.Id;
                await _boms.Add(bom, token);
                await _bomDetails.AddRange(bomLines.Select(line => ToLineEntity(line, bom.Id)).ToList(), token);

                var bomProducts = await _bomProducts.Where(bp => bp.BomId == bom.Id && bp.ProductId == entity.Id, ct);
                if (bomProducts is null || !bomProducts.Any())
                {
                    var bomProduct = new Entities.BomProduct
                    {
                        BomId = bom.Id,
                        ProductId = entity.Id
                    };
                    await _bomProducts.Add(bomProduct, token);
                }
            }

            // 2. Map + insert routing
            foreach (var r in routingRequests)
            {
                r.ProductId = (long)entity.Id;

                var routing = _mapper.Map<Entities.Routing>(r);
                var routingLines = r.RoutingOperations ?? new List<RoutingOperationRequest>();

                routing.ProductId = (long)entity.Id;
                await _routing.Add(routing, token);
                await _routingOp.AddRange(routingLines.Select(line => ToLineEntity(line, routing.Id)).ToList(), token);

                var routingProducts = await _routingProducts.Where(rp => rp.RoutingId == routing.Id && rp.ProductId == entity.Id, ct);
                if (routingProducts is null || !routingProducts.Any())
                {
                    var routingProduct = new Entities.RoutingProduct
                    {
                        RoutingId = routing.Id,
                        ProductId = entity.Id
                    };
                    await _routingProducts.Add(routingProduct, token);
                }
            }

            return Result<ProductDto>.Success(_mapper.Map<ProductDto>(entity));
        }, ct);
    }

    public async Task<Result<ProductDto>> UpdateAsync(ulong id, ProductRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);

        if (entity is null)
        {
            return Result<ProductDto>.Failure($"Product {id} was not found.");
        }

        // Check duplicate ProductCode
        var existing = await _repository.FirstOrDefault(x => x.Id != id && x.ProductCode == request.ProductCode, ct);

        if (existing is not null)
        {
            return Result<ProductDto>.Failure($"Product '{request.ProductCode}' already exists.");
        }

        // Load existing BOMs
        var storedBoms = await _boms.Where(x => x.ProductId == (long)id, ct);

        var bomRequests = request.Boms;

        var keptBomIds = (bomRequests ?? new List<BomRequest>())
            .Where(x => x.Id != 0)
            .Select(x => x.Id)
            .ToHashSet();

        // Reject BOMs that don't belong to this Product
        var foreignBomIds = keptBomIds
            .Where(bomId => storedBoms.All(x => x.Id != bomId))
            .ToList();

        if (foreignBomIds.Count > 0)
        {
            return Result<ProductDto>.Failure($"BOM(s) {string.Join(", ", foreignBomIds)} do not belong to Product {id}.");
        }

        // Load existing Routings
        var storedRoutings = await _routing.Where(x => x.ProductId == (long)id, ct);

        var routingRequests = request.Routings;

        var keptRoutingIds = (routingRequests ?? new List<RoutingRequest>())
            .Where(x => x.Id != 0)
            .Select(x => x.Id)
            .ToHashSet();

        // Reject BOMs that don't belong to this Product
        var foreignRoutingIds = keptRoutingIds
            .Where(rouId => storedRoutings.All(x => x.Id != rouId))
            .ToList();

        if (foreignRoutingIds.Count > 0)
        {
            return Result<ProductDto>.Failure($"Routing(s) {string.Join(", ", foreignRoutingIds)} do not belong to Product {id}.");
        }

        if (routingRequests is not null)
        {
            var machineCheck = await ValidateRoutingMachinesAsync(routingRequests, ct);
            if (!machineCheck.Succeeded)
            {
                return Result<ProductDto>.Failure(machineCheck.Error!);
            }
        }

        _mapper.Map(request, entity);

        return await _unitOfWork.ExecuteAsync(async token =>
        {

            await _repository.Update(entity, token);

            //Process boms
            if (bomRequests is not null)
            {
                // =========================
                // 2. Delete removed BOMs
                // =========================
                var bomRemoves = storedBoms
                    .Where(x => !keptBomIds.Contains(x.Id))
                    .ToList();

                foreach (var bom in bomRemoves)
                {
                    var details = await _bomDetails.Where(
                        x => x.BomId == (long)bom.Id,
                        token);

                    await _bomDetails.DeleteRange(details, token);
                }

                await _boms.DeleteRange(bomRemoves, token);

                var bomProductRemoves = await _bomProducts.Where(bp => bomRemoves.Select(x=>x.Id).Contains(bp.BomId) && bp.ProductId == id, ct);
                if (bomProductRemoves is not null && bomProductRemoves.Any())
                {
                    await _bomProducts.DeleteRange(bomProductRemoves, token);
                }

                // =========================
                // 3. Update / Add BOM
                // =========================
                foreach (var bomRequest in bomRequests)
                {
                    Entities.Bom bom;

                    if (bomRequest.Id != 0)
                    {
                        // -------------------------
                        // Update existing BOM
                        // -------------------------
                        bom = storedBoms.First(x => x.Id == bomRequest.Id);

                        _mapper.Map(bomRequest, bom);

                        // Đảm bảo BOM vẫn thuộc Product hiện tại
                        bom.ProductId = (long)id;

                        await _boms.Update(bom, token);
                    }
                    else
                    {
                        // -------------------------
                        // Add new BOM
                        // -------------------------
                        bomRequest.ProductId = (long)id;

                        bom = _mapper.Map<Entities.Bom>(bomRequest);
                        bom.ProductId = (long)id;

                        await _boms.Add(bom, token);
                    }

                    // =========================
                    // 4. Update / Add BOM Details
                    // =========================
                    var details = bomRequest.BomDetails;

                    if (details is null)
                        continue;

                    var storedDetails = await _bomDetails.Where(
                        x => x.BomId == (long)bom.Id,
                        token);

                    var keptDetailIds = details
                        .Where(x => x.Id != 0)
                        .Select(x => x.Id)
                        .ToHashSet();

                    // Delete removed details
                    var detailRemoves = storedDetails
                        .Where(x => !keptDetailIds.Contains(x.Id))
                        .ToList();

                    await _bomDetails.DeleteRange(detailRemoves, token);

                    // Update existing details
                    foreach (var detailRequest in details.Where(x => x.Id != 0))
                    {
                        var detail = storedDetails.First(x => x.Id == detailRequest.Id);

                        _mapper.Map(detailRequest, detail);

                        // Không cho phép đổi BOM
                        detail.BomId = (long)bom.Id;

                        await _bomDetails.Update(detail, token);
                    }

                    // Add new details
                    var detailAdds = details
                        .Where(x => x.Id == 0)
                        .Select(x => ToLineEntity(x, bom.Id))
                        .ToList();

                    await _bomDetails.AddRange(detailAdds, token);

                    var bomProducts = await _bomProducts.Where(bp => bp.BomId == bom.Id && bp.ProductId == id, ct);
                    if (bomProducts is null || !bomProducts.Any())
                    {
                        var bomProduct = new Entities.BomProduct
                        {
                            BomId = bom.Id,
                            ProductId = entity.Id
                        };
                        await _bomProducts.Add(bomProduct, token);
                    }
                }
            }

            //Process routing
            if (routingRequests is not null)
            {
                // =========================
                // 2. Delete removed Routings
                // =========================
                var routingRemoves = storedRoutings
                    .Where(x => !keptRoutingIds.Contains(x.Id))
                    .ToList();

                foreach (var rou in routingRemoves)
                {
                    var details = await _routingOp.Where(
                        x => x.RoutingId == rou.Id,
                        token);

                    await _routingOp.DeleteRange(details, token);
                }

                await _routing.DeleteRange(routingRemoves, token);

                var routingProductRemoves = await _routingProducts.Where(rp => routingRemoves.Select(x => x.Id).Contains(rp.RoutingId ?? 0) 
                                                                            && rp.ProductId == id, ct);
                if (routingProductRemoves is not null && routingProductRemoves.Any())
                {
                    await _routingProducts.DeleteRange(routingProductRemoves, token);
                }

                // =========================
                // 3. Update / Add Routing
                // =========================
                foreach (var request in routingRequests)
                {
                    Entities.Routing routing;

                    if (request.Id != 0)
                    {
                        // -------------------------
                        // Update existing BOM
                        // -------------------------
                        routing = storedRoutings.First(x => x.Id == request.Id);

                        _mapper.Map(request, routing);

                        // Đảm bảo BOM vẫn thuộc Product hiện tại
                        routing.ProductId = (long)id;

                        await _routing.Update(routing, token);
                    }
                    else
                    {
                        // -------------------------
                        // Add new BOM
                        // -------------------------
                        request.ProductId = (long)id;

                        routing = _mapper.Map<Entities.Routing>(request);
                        routing.ProductId = (long)id;

                        await _routing.Add(routing, token);
                    }

                    // =========================
                    // 4. Update / Add BOM Details
                    // =========================
                    var details = request.RoutingOperations;

                    if (details is null) continue;

                    var storedDetails = await _routingOp.Where(x => x.RoutingId == routing.Id, token);

                    var keptDetailIds = details.Where(x => x.Id != 0)
                                                .Select(x => x.Id)
                                                .ToHashSet();

                    // Delete removed details
                    var detailRemoves = storedDetails
                        .Where(x => !keptDetailIds.Contains(x.Id))
                        .ToList();

                    await _routingOp.DeleteRange(detailRemoves, token);

                    // Update existing details
                    foreach (var detailRequest in details.Where(x => x.Id != 0))
                    {
                        var detail = storedDetails.FirstOrDefault(x => x.Id == detailRequest.Id);
                        if (detail is null)
                        {
                            throw new RFactory.Shared.Exceptions.BusinessException(
                                $"Routing operation {detailRequest.Id} does not belong to Routing {routing.Id}.");
                        }

                        _mapper.Map(detailRequest, detail);

                        // Không cho phép đổi BOM
                        detail.RoutingId = routing.Id;
                        detail.MachineId = detailRequest.MachineId is > 0 ? detailRequest.MachineId : null;

                        await _routingOp.Update(detail, token);
                    }

                    // Add new details
                    var detailAdds = details
                        .Where(x => x.Id == 0)
                        .Select(x => ToLineEntity(x, routing.Id))
                        .ToList();

                    await _routingOp.AddRange(detailAdds, token);

                    var routingProducts = await _routingProducts.Where(rp => rp.RoutingId == routing.Id && rp.ProductId == id, ct);
                    if (routingProducts is null || !routingProducts.Any())
                    {
                        var routingProduct = new Entities.RoutingProduct
                        {
                            RoutingId = routing.Id,
                            ProductId = entity.Id
                        };
                        await _routingProducts.Add(routingProduct, token);
                    }
                }
            }

            return Result<ProductDto>.Success(_mapper.Map<ProductDto>(entity));

        }, ct);
    }

    /// <summary>
    /// Refuses while the product owns a BOM, or appears as a component inside somebody
    /// else's BOM — deleting it would leave either set pointing at a row that is gone.
    /// </summary>
    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result.Failure($"Product {id} was not found.");
        }

        var productId = (long)id;

        var ownBoms = await _boms.Where(b => b.ProductId == productId, ct);
        if (ownBoms.Count > 0)
        {
            return Result.Failure($"Product {id} still owns {ownBoms.Count} BOM(s). Remove them first.");
        }

        var usedAsComponent = await _bomDetails.Where(d => d.ProductId == productId, ct);
        if (usedAsComponent.Count > 0)
        {
            return Result.Failure($"Product {id} is used as a component in {usedAsComponent.Count} BOM line(s).");
        }

        await _repository.Delete(entity, ct);
        return Result.Success();
    }


    private Entities.BomDetail ToLineEntity(BomDetailRequest line, ulong id)
    {
        var entity = _mapper.Map<Entities.BomDetail>(line);
        entity.BomId = (long)id;
        return entity;
    }

    private Entities.RoutingOperation ToLineEntity(RoutingOperationRequest line, ulong id)
    {
        var entity = _mapper.Map<Entities.RoutingOperation>(line);
        entity.RoutingId = id;
        entity.MachineId = line.MachineId is > 0 ? line.MachineId : null;
        return entity;
    }

    private async Task<Result> ValidateRoutingMachinesAsync(IEnumerable<RoutingRequest> routings, CancellationToken ct)
    {
        var machineIds = routings
            .Where(r => r.RoutingOperations is not null)
            .SelectMany(r => r.RoutingOperations!)
            .Where(op => op.MachineId is > 0)
            .Select(op => op.MachineId!.Value)
            .Distinct()
            .ToList();

        if (machineIds.Count == 0) return Result.Success();

        var found = await _machines.Where(m => machineIds.Contains(m.Id), ct);
        var foundIds = found.Select(m => m.Id).ToHashSet();
        var missing = machineIds.Where(id => !foundIds.Contains(id)).ToList();
        if (missing.Count > 0)
        {
            return Result.Failure($"Device / machine #{string.Join(", #", missing)} was not found.");
        }

        return Result.Success();
    }
}

public class BomService : IBomService
{
    private readonly IRepository<Entities.Bom> _repository;
    private readonly IRepository<Entities.BomDetail> _detailRepo;
    private readonly IRepository<Entities.BomProduct> _bomProductRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public BomService(
        IRepository<Entities.Bom> repository,
        IRepository<Entities.BomDetail> detailRepo,
        IRepository<Entities.BomProduct> bomProductRepo,
        IUnitOfWork unitOfWork,
        IMapper mapper)
    {
        _repository = repository;
        _detailRepo = detailRepo;
        _bomProductRepo = bomProductRepo;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<List<BomDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<BomDto>>(await _repository.GetAll(ct));

    public async Task<BomDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<BomDto>(entity);
    }

    public async Task<Result<BomDto>> CreateAsync(UpdateBomRequest request, CancellationToken ct = default)
    {
        var existing = await _repository.FirstOrDefault(t => t.BomCode == request.BomCode, ct);
        if (existing is not null)
        {
            return Result<BomDto>.Failure($"BOM '{request.BomCode}' already exists.");
        }

        var entity = _mapper.Map<Entities.Bom>(request);
        var details = request.BomDetails ?? new List<BomDetailRequest>();
        var products = request.BomProducts ?? new List<BomProductRequest>();
        return await _unitOfWork.ExecuteAsync(async token =>
        {
            await _repository.Add(entity, token);

            // 2. Map + insert Details
            await _detailRepo.AddRange(details.Select(b => ToLineEntity(b, entity.Id)).ToList(), token);
            await _bomProductRepo.AddRange(products.Select(b => ToProductLineEntity(b, entity.Id)).ToList(), token);

            return Result<BomDto>.Success(_mapper.Map<BomDto>(entity));
        }, ct);
    }

    public async Task<Result<BomDto>> UpdateAsync(ulong id, UpdateBomRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<BomDto>.Failure($"BOM {id} was not found.");
        }

        var existing = await _repository.FirstOrDefault(t => t.Id != id && t.BomCode == request.BomCode, ct);
        if (existing is not null)
        {
            return Result<BomDto>.Failure($"BOM '{request.BomCode}' already exists.");
        }


        var storeds = await _detailRepo.Where(l => l.BomId == (long)id, ct);
        var details = request.BomDetails;
        var keptIds = (details ?? new List<BomDetailRequest>())
            .Where(line => line.Id != 0)
            .Select(line => line.Id)
            .ToHashSet();

        // The list replaces the whole set, so an id from another receipt would be edited
        // here and dropped from where it belongs. Reject the payload instead.
        var foreigns = keptIds.Where(lineId => storeds.All(s => s.Id != lineId)).ToList();
        if (foreigns.Count > 0)
        {
            return Result<BomDto>.Failure($"Bom Detail(s) {string.Join(", ", foreigns)} do not belong to BOM {id}.");
        }


        var storedProducts = await _bomProductRepo.Where(l => l.BomId == id, ct);
        var products = request.BomProducts;
        var keptProductIds = (products ?? new List<BomProductRequest>())
            .Where(line => line.Id != 0)
            .Select(line => line.Id)
            .ToHashSet();

        // The list replaces the whole set, so an id from another receipt would be edited
        // here and dropped from where it belongs. Reject the payload instead.
        var foreignProducts = keptProductIds.Where(lineId => storedProducts.All(s => s.Id != lineId)).ToList();
        if (foreignProducts.Count > 0)
        {
            return Result<BomDto>.Failure($"Bom Product(s) {string.Join(", ", foreignProducts)} do not belong to BOM {id}.");
        }

        _mapper.Map(request, entity);

        return await _unitOfWork.ExecuteAsync(async token =>
        {
            await _repository.Update(entity, token);

            // A null list means the caller is editing the header only; an empty one means
            // the receipt really has no lines left.


            if (details is not null)
            {
                await _detailRepo.DeleteRange(storeds.Where(s => !keptIds.Contains(s.Id)).ToList(), token);

                foreach (var line in details.Where(l => l.Id != 0))
                {
                    var target = storeds.First(s => s.Id == line.Id);
                    _mapper.Map(line, target);
                    await _detailRepo.Update(target, token);
                }

                await _detailRepo.AddRange(details.Where(l => l.Id == 0).Select(line => ToLineEntity(line, id)).ToList(), token);
            }
            if (products is not null)
            {
                await _bomProductRepo.DeleteRange(storedProducts.Where(s => !keptProductIds.Contains(s.Id)).ToList(), token);

                foreach (var line in products.Where(l => l.Id != 0))
                {
                    var target = storedProducts.First(s => s.Id == line.Id);
                    _mapper.Map(line, target);
                    await _bomProductRepo.Update(target, token);
                }

                await _bomProductRepo.AddRange(products.Where(l => l.Id == 0).Select(line => ToProductLineEntity(line, id)).ToList(), token);
            }

            return Result<BomDto>.Success(_mapper.Map<BomDto>(entity));
        }, ct);
    }

    /// <summary>Deletes the BOM together with its lines — the lines exist only for it.</summary>
    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result.Failure($"BOM {id} was not found.");
        }

        //var bomId = (long)id;
        await _detailRepo.DeleteRange(await _detailRepo.Where(d => d.BomId == (long)id, ct), ct);
        await _bomProductRepo.DeleteRange(await _bomProductRepo.Where(d => d.BomId == id, ct), ct);
        await _repository.Delete(entity, ct);
        return Result.Success();
    }

    private Entities.BomDetail ToLineEntity(BomDetailRequest line, ulong id)
    {
        var entity = _mapper.Map<Entities.BomDetail>(line);
        entity.BomId = (long)id;
        return entity;
    }
    private Entities.BomProduct ToProductLineEntity(BomProductRequest line, ulong id)
    {
        var entity = _mapper.Map<Entities.BomProduct>(line);
        entity.BomId = id;
        return entity;
    }
}

public class BomDetailService : IBomDetailService
{
    private readonly IRepository<Entities.BomDetail> _repository;
    private readonly IMapper _mapper;

    public BomDetailService(IRepository<Entities.BomDetail> repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<List<BomDetailDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<BomDetailDto>>(await _repository.GetAll(ct));

    public async Task<BomDetailDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<BomDetailDto>(entity);
    }

    public async Task<Result<BomDetailDto>> CreateAsync(BomDetailRequest request, CancellationToken ct = default)
    {
        var entity = _mapper.Map<Entities.BomDetail>(request);
        await _repository.Add(entity, ct);
        return Result<BomDetailDto>.Success(_mapper.Map<BomDetailDto>(entity));
    }

    public async Task<Result<BomDetailDto>> UpdateAsync(ulong id, BomDetailRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<BomDetailDto>.Failure($"BOM line {id} was not found.");
        }

        _mapper.Map(request, entity);
        await _repository.Update(entity, ct);
        return Result<BomDetailDto>.Success(_mapper.Map<BomDetailDto>(entity));
    }

    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var deleted = await _repository.DeleteById(id, ct);
        return deleted ? Result.Success() : Result.Failure($"BOM line {id} was not found.");
    }
}
public class BomProductService : IBomProductService
{
    private readonly IRepository<Entities.BomProduct> _repository;
    private readonly IMapper _mapper;

    public BomProductService(IRepository<Entities.BomProduct> repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<List<BomProductDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<BomProductDto>>(await _repository.GetAll(ct));

    public async Task<BomProductDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<BomProductDto>(entity);
    }

    public async Task<Result<BomProductDto>> CreateAsync(BomProductRequest request, CancellationToken ct = default)
    {
        var entity = _mapper.Map<Entities.BomProduct>(request);
        await _repository.Add(entity, ct);
        return Result<BomProductDto>.Success(_mapper.Map<BomProductDto>(entity));
    }

    public async Task<Result<BomProductDto>> UpdateAsync(ulong id, BomProductRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<BomProductDto>.Failure($"BOM product {id} was not found.");
        }

        _mapper.Map(request, entity);
        await _repository.Update(entity, ct);
        return Result<BomProductDto>.Success(_mapper.Map<BomProductDto>(entity));
    }

    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var deleted = await _repository.DeleteById(id, ct);
        return deleted ? Result.Success() : Result.Failure($"BOM product {id} was not found.");
    }
}

public class RoutingService : IRoutingService
{
    private readonly IRepository<Entities.Routing> _repository;
    private readonly IRepository<Entities.RoutingOperation> _opsRepo;
    private readonly IRepository<Entities.RoutingProduct> _routingProductRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public RoutingService(
        IRepository<Entities.Routing> repository,
        IRepository<Entities.RoutingOperation> opsRepo,
        IRepository<Entities.RoutingProduct> routingProductRepo,
        IUnitOfWork unitOfWork,
        IMapper mapper)
    {
        _repository = repository;
        _opsRepo = opsRepo;
        _routingProductRepo = routingProductRepo;   
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<List<RoutingDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<RoutingDto>>(await _repository.GetAll(ct));

    public async Task<RoutingDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<RoutingDto>(entity);
    }

    public async Task<Result<RoutingDto>> CreateAsync(UpdateRoutingRequest request, CancellationToken ct = default)
    {
        var existing = await _repository.FirstOrDefault(t => t.RoutingCode == request.RoutingCode, ct);
        if (existing is not null)
        {
            return Result<RoutingDto>.Failure($"Routing '{request.RoutingCode}' already exists.");
        }

        var entity = _mapper.Map<Entities.Routing>(request);
        var routingOperations = request.RoutingOperations ?? new List<RoutingOperationRequest>();
        var products = request.RoutingProducts ?? new List<RoutingProductRequest>();

        return await _unitOfWork.ExecuteAsync(async token =>
        {
            await _repository.Add(entity, token);

            // 2. Map + insert Details
            await _opsRepo.AddRange(routingOperations.Select(b => ToLineEntity(b, entity.Id)).ToList(), token);
            await _routingProductRepo.AddRange(products.Select(b => ToProductLineEntity(b, entity.Id)).ToList(), token);

            return Result<RoutingDto>.Success(_mapper.Map<RoutingDto>(entity));
        }, ct);
    }

    public async Task<Result<RoutingDto>> UpdateAsync(ulong id, UpdateRoutingRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<RoutingDto>.Failure($"Routing {id} was not found.");
        }

        var existing = await _repository.FirstOrDefault(t => t.Id != id && t.RoutingCode == request.RoutingCode, ct);
        if (existing is not null)
        {
            return Result<RoutingDto>.Failure($"Routing '{request.RoutingCode}' already exists.");
        }

        var storeds = await _opsRepo.Where(l => l.RoutingId == id, ct);
        var routingOperations = request.RoutingOperations;
        var keptIds = (routingOperations ?? new List<RoutingOperationRequest>())
            .Where(line => line.Id != 0)
            .Select(line => line.Id)
            .ToHashSet();

        // The list replaces the whole set, so an id from another receipt would be edited
        // here and dropped from where it belongs. Reject the payload instead.
        var foreigns = keptIds.Where(lineId => storeds.All(s => s.Id != lineId)).ToList();
        if (foreigns.Count > 0)
        {
            return Result<RoutingDto>.Failure($"Routing Operation(s) {string.Join(", ", foreigns)} do not belong to Routing {id}.");
        }


        var storedProducts = await _routingProductRepo.Where(l => l.RoutingId == id, ct);
        var products = request.RoutingProducts;
        var keptProductIds = (products ?? new List<RoutingProductRequest>())
            .Where(line => line.Id != 0)
            .Select(line => line.Id)
            .ToHashSet();

        // The list replaces the whole set, so an id from another receipt would be edited
        // here and dropped from where it belongs. Reject the payload instead.
        var foreignProducts = keptProductIds.Where(lineId => storedProducts.All(s => s.Id != lineId)).ToList();
        if (foreignProducts.Count > 0)
        {
            return Result<RoutingDto>.Failure($"Routing Product(s) {string.Join(", ", foreignProducts)} do not belong to Routing {id}.");
        }

        _mapper.Map(request, entity);

        return await _unitOfWork.ExecuteAsync(async token =>
        {
            await _repository.Update(entity, token);

            // A null list means the caller is editing the header only; an empty one means
            // the receipt really has no lines left.


            if (routingOperations is not null)
            {
                await _opsRepo.DeleteRange(storeds.Where(s => !keptIds.Contains(s.Id)).ToList(), token);

                foreach (var line in routingOperations.Where(l => l.Id != 0))
                {
                    var target = storeds.First(s => s.Id == line.Id);
                    _mapper.Map(line, target);
                    await _opsRepo.Update(target, token);
                }

                await _opsRepo.AddRange(routingOperations.Where(l => l.Id == 0).Select(line => ToLineEntity(line, id)).ToList(), token);
            }
            if (products is not null)
            {
                await _routingProductRepo.DeleteRange(storedProducts.Where(s => !keptProductIds.Contains(s.Id)).ToList(), token);

                foreach (var line in products.Where(l => l.Id != 0))
                {
                    var target = storedProducts.First(s => s.Id == line.Id);
                    _mapper.Map(line, target);
                    await _routingProductRepo.Update(target, token);
                }

                await _routingProductRepo.AddRange(products.Where(l => l.Id == 0).Select(line => ToProductLineEntity(line, id)).ToList(), token);
            }

            return Result<RoutingDto>.Success(_mapper.Map<RoutingDto>(entity));
        }, ct);
    }

    /// <summary>Deletes the routing together with its operations — they exist only for it.</summary>
    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result.Failure($"Routing {id} was not found.");
        }

        //var routingId = (long)id;
        await _opsRepo.DeleteRange(await _opsRepo.Where(o => o.RoutingId == id, ct), ct);
        await _routingProductRepo.DeleteRange(await _routingProductRepo.Where(o => o.RoutingId == id, ct), ct);
        await _repository.Delete(entity, ct);
        return Result.Success();
    }

    private Entities.RoutingOperation ToLineEntity(RoutingOperationRequest line, ulong id)
    {
        var entity = _mapper.Map<Entities.RoutingOperation>(line);
        entity.RoutingId = id;
        return entity;
    }
    private Entities.RoutingProduct ToProductLineEntity(RoutingProductRequest line, ulong id)
    {
        var entity = _mapper.Map<Entities.RoutingProduct>(line);
        entity.RoutingId = id;
        return entity;
    }
}

public class RoutingOperationService : IRoutingOperationService
{
    private readonly IRepository<Entities.RoutingOperation> _repository;
    private readonly IRepository<Entities.Machine> _machines;
    private readonly IMapper _mapper;

    public RoutingOperationService(
        IRepository<Entities.RoutingOperation> repository,
        IRepository<Entities.Machine> machines,
        IMapper mapper)
    {
        _repository = repository;
        _machines = machines;
        _mapper = mapper;
    }

    public async Task<List<RoutingOperationDto>> GetAllAsync(CancellationToken ct = default)
    {
        var items = _mapper.Map<List<RoutingOperationDto>>(await _repository.GetAll(ct));
        await HydrateMachinesAsync(items, ct);
        return items;
    }

    public async Task<RoutingOperationDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null) return null;
        var dto = _mapper.Map<RoutingOperationDto>(entity);
        await HydrateMachinesAsync(new[] { dto }, ct);
        return dto;
    }

    public async Task<Result<RoutingOperationDto>> CreateAsync(RoutingOperationRequest request, CancellationToken ct = default)
    {
        var machineId = request.MachineId is > 0 ? request.MachineId : null;
        if (machineId.HasValue && await _machines.GetById(machineId.Value, ct) is null)
        {
            return Result<RoutingOperationDto>.Failure($"Machine {machineId.Value} was not found.");
        }

        var entity = _mapper.Map<Entities.RoutingOperation>(request);
        entity.MachineId = machineId;
        await _repository.Add(entity, ct);

        var dto = _mapper.Map<RoutingOperationDto>(entity);
        await HydrateMachinesAsync(new[] { dto }, ct);
        return Result<RoutingOperationDto>.Success(dto);
    }

    public async Task<Result<RoutingOperationDto>> UpdateAsync(ulong id, RoutingOperationRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<RoutingOperationDto>.Failure($"Routing operation {id} was not found.");
        }

        var machineId = request.MachineId is > 0 ? request.MachineId : null;
        if (machineId.HasValue && await _machines.GetById(machineId.Value, ct) is null)
        {
            return Result<RoutingOperationDto>.Failure($"Machine {machineId.Value} was not found.");
        }

        _mapper.Map(request, entity);
        entity.MachineId = machineId;
        await _repository.Update(entity, ct);

        var dto = _mapper.Map<RoutingOperationDto>(entity);
        await HydrateMachinesAsync(new[] { dto }, ct);
        return Result<RoutingOperationDto>.Success(dto);
    }

    private async Task HydrateMachinesAsync(IEnumerable<RoutingOperationDto> items, CancellationToken ct)
    {
        var list = items.ToList();
        var machineIds = list.Where(i => i.MachineId is > 0).Select(i => i.MachineId!.Value).Distinct().ToList();
        if (machineIds.Count == 0) return;

        var machines = await _machines.Where(m => machineIds.Contains(m.Id), ct);
        var map = machines.ToDictionary(m => m.Id);
        foreach (var item in list)
        {
            if (item.MachineId.HasValue && map.TryGetValue(item.MachineId.Value, out var m))
            {
                item.MachineCode = m.MachineCode;
                item.MachineName = m.MachineName;
            }
        }
    }

    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var deleted = await _repository.DeleteById(id, ct);
        return deleted ? Result.Success() : Result.Failure($"Routing operation {id} was not found.");
    }
}

public class RoutingProductService : IRoutingProductService
{
    private readonly IRepository<Entities.RoutingProduct> _repository;
    private readonly IMapper _mapper;

    public RoutingProductService(IRepository<Entities.RoutingProduct> repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<List<RoutingProductDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<RoutingProductDto>>(await _repository.GetAll(ct));

    public async Task<RoutingProductDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        return entity is null ? null : _mapper.Map<RoutingProductDto>(entity);
    }

    public async Task<Result<RoutingProductDto>> CreateAsync(RoutingProductRequest request, CancellationToken ct = default)
    {
        var entity = _mapper.Map<Entities.RoutingProduct>(request);
        await _repository.Add(entity, ct);
        return Result<RoutingProductDto>.Success(_mapper.Map<RoutingProductDto>(entity));
    }

    public async Task<Result<RoutingProductDto>> UpdateAsync(ulong id, RoutingProductRequest request, CancellationToken ct = default)
    {
        var entity = await _repository.GetById(id, ct);
        if (entity is null)
        {
            return Result<RoutingProductDto>.Failure($"Routing product {id} was not found.");
        }

        _mapper.Map(request, entity);
        await _repository.Update(entity, ct);
        return Result<RoutingProductDto>.Success(_mapper.Map<RoutingProductDto>(entity));
    }

    public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
    {
        var deleted = await _repository.DeleteById(id, ct);
        return deleted ? Result.Success() : Result.Failure($"Routing product {id} was not found.");
    }
}
