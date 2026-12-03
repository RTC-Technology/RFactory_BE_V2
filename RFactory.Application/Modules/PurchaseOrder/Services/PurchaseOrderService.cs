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

namespace RFactory.Application.Modules.PurchaseOrder.Services
{
    public class PurchaseOrderService : IPurchaseOrderService
    {
        private readonly IRepository<Entities.PurchaseOrder> _po;
        private readonly IRepository<Entities.PurchaseOrderDetail> _poDetail;
        private readonly IRepository<Entities.PurchaseOrderDeliverySchedule> _schedule;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public PurchaseOrderService(
            IRepository<Entities.PurchaseOrder> po,
            IRepository<Entities.PurchaseOrderDetail> poDetail,
            IRepository<Entities.PurchaseOrderDeliverySchedule> schedule,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _po = po;
            _poDetail = poDetail;
            _schedule = schedule;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<PurchaseOrderDto>> CreateAsync(PurchaseOrderRequest request, CancellationToken ct = default)
        {
            var existing = await _po.FirstOrDefault(t => t.Pono == request.Pono, ct);
            if (existing is not null)
            {
                return Result<PurchaseOrderDto>.Failure($"Purchase order '{request.Pono}' already exists.");
            }

            var entity = _mapper.Map<Entities.PurchaseOrder>(request);
            var lines = request.PurchaseOrderDetailRequests ?? new List<PurchaseOrderDetailRequest>();
            //var schedules = lines.SelectMany(x => x.PurchaseOrderDeliveryScheduleRequests ?? new List<PurchaseOrderDeliveryScheduleRequest>());

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                // Two saves rather than one: the lines need the id the database generates for
                // the receipt, which is only known once the receipt is in.
                await _po.Add(entity, token);

                // 2. Map + insert Details
                var detailEntities = lines.Select(line => ToLineEntity(line, entity.Id)).ToList();
                await _poDetail.AddRange(detailEntities, token);

                // 3. Map + insert Schedules
                //var scheduleEntities = new List<Entities.PurchaseOrderDeliverySchedule>();

                //for (var i = 0; i < lines.Count; i++)
                //{
                //    var line = lines[i];
                //    var detailEntity = detailEntities[i];

                //    var schedules = line.PurchaseOrderDeliveryScheduleRequests ?? new List<PurchaseOrderDeliveryScheduleRequest>();

                //    scheduleEntities.AddRange(schedules.Select(schedule => ToScheduleEntity(schedule, detailEntity.Id)));
                //}

                //if (scheduleEntities.Count > 0) await _schedule.AddRange(scheduleEntities, token);

                return Result<PurchaseOrderDto>.Success(_mapper.Map<PurchaseOrderDto>(entity));
            }, ct);
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _po.GetById(id, ct);
            if (entity is null)
            {
                return Result.Failure($"Purchase order {id} was not found.");
            }

            //var receiptId = (long)id;
            var lines = await _poDetail.Where(p => p.PurchaseOrderId == id, ct);
            var schedules = await _schedule.Where(x => lines.Select(l => l.Id).Contains(x.PurchaseOrderDetailId), ct);

            // The lines belong to this receipt and nothing else, so they go with it instead of
            // blocking the delete — deleting is soft on both, and the pair moves together.
            return await _unitOfWork.ExecuteAsync<Result>(async token =>
            {
                await _schedule.DeleteRange(schedules, token);
                await _poDetail.DeleteRange(lines, token);
                await _po.Delete(entity, token);

                return Result.Success();
            }, ct);
        }

        public async Task<List<PurchaseOrderDto>> GetAllAsync(CancellationToken ct = default)
        //=> _mapper.Map<List<PurchaseOrderDto>>(await _po.GetAll(ct));
        {
            var pos = _mapper.Map<List<PurchaseOrderDto>>(await _po.GetAll(ct)); ;
            var details = _mapper.Map<List<PurchaseOrderDetailDto>>(await _poDetail.GetAll(ct)); ;
            foreach (var po in pos)
            {
                po.PurchaseOrderDetails = _mapper.Map<List<PurchaseOrderDetailDto>>(details.Where(x => x.PurchaseOrderId == po.Id).ToList());
            }

            return pos;
        }

        public async Task<PurchaseOrderDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _po.GetById(id, ct);
            return entity is null ? null : _mapper.Map<PurchaseOrderDto>(entity);
        }

        public async Task<Result<PurchaseOrderDto>> UpdateAsync(ulong id, PurchaseOrderRequest request, CancellationToken ct = default)
        {
            var entity = await _po.GetById(id, ct);
            if (entity is null)
            {
                return Result<PurchaseOrderDto>.Failure($"Purchase order {id} was not found.");
            }

            var existing = await _po.FirstOrDefault(t => t.Id != id && t.Pono == request.Pono, ct);
            if (existing is not null)
            {
                return Result<PurchaseOrderDto>.Failure($"Purchase order '{request.Pono}' already exists.");
            }

            //var receiptId = (long)id;
            var stored = await _poDetail.Where(l => l.PurchaseOrderId == id, ct);

            var lines = request.PurchaseOrderDetailRequests;
            var keptIds = (lines ?? new List<PurchaseOrderDetailRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            // The list replaces the whole set, so an id from another receipt would be edited
            // here and dropped from where it belongs. Reject the payload instead.
            var foreign = keptIds.Where(lineId => stored.All(s => s.Id != lineId)).ToList();
            if (foreign.Count > 0)
            {
                return Result<PurchaseOrderDto>.Failure(
                    $"Line(s) {string.Join(", ", foreign)} do not belong to Purchase order {id}.");
            }

            _mapper.Map(request, entity);

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _po.Update(entity, token);

                // A null list means the caller is editing the header only; an empty one means
                // the receipt really has no lines left.
                if (lines is not null)
                {
                    var lineRemoves = stored.Where(s => !keptIds.Contains(s.Id)).ToList();
                    foreach (var line in lineRemoves)
                    {
                        var scheduleStored = await _schedule.Where(x => x.PurchaseOrderDetailId == line.Id);
                        await _schedule.DeleteRange(scheduleStored, token);
                    }


                    await _poDetail.DeleteRange(lineRemoves, token);

                    foreach (var line in lines.Where(l => l.Id != 0))
                    {
                        var target = stored.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _poDetail.Update(target, token);
                    }

                    await _poDetail.AddRange(lines.Where(l => l.Id == 0).Select(line => ToLineEntity(line, id)).ToList(), token);
                }

                return Result<PurchaseOrderDto>.Success(_mapper.Map<PurchaseOrderDto>(entity));
            }, ct);
        }

        private Entities.PurchaseOrderDetail ToLineEntity(PurchaseOrderDetailRequest line, ulong purchaseOrderId)
        {
            var entity = _mapper.Map<Entities.PurchaseOrderDetail>(line);
            entity.PurchaseOrderId = purchaseOrderId;
            return entity;
        }


    }

    public class PurchaseOrderDetailService : IPurchaseOrderDetailService
    {
        private readonly IRepository<Entities.PurchaseOrderDetail> _repository;
        private readonly IRepository<Entities.PurchaseOrderDeliverySchedule> _schedule;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public PurchaseOrderDetailService(
            IRepository<Entities.PurchaseOrderDetail> repository,
            IRepository<Entities.PurchaseOrderDeliverySchedule> schedule,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _schedule = schedule;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<PurchaseOrderDetailDto>> CreateAsync(PurchaseOrderDetailRequest request, CancellationToken ct = default)
        {
            //var existing = await _po.FirstOrDefault(t => t.Pono == request.Pono, ct);
            //if (existing is not null)
            //{
            //    return Result<PurchaseOrderDto>.Failure($"Purchase order '{request.Pono}' already exists.");
            //}

            var entity = _mapper.Map<Entities.PurchaseOrderDetail>(request);
            var lines = request.PurchaseOrderDeliveryScheduleRequests ?? new List<PurchaseOrderDeliveryScheduleRequest>();
            //var schedules = lines.SelectMany(x => x.PurchaseOrderDeliveryScheduleRequests ?? new List<PurchaseOrderDeliveryScheduleRequest>());

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                // Two saves rather than one: the lines need the id the database generates for
                // the receipt, which is only known once the receipt is in.
                //await _po.Add(entity, token);

                // 2. Map + insert Details
                //var detailEntities = ;
                await _schedule.AddRange(lines.Select(line => ToScheduleEntity(line, entity.Id)).ToList(), token);

                // 3. Map + insert Schedules
                //var scheduleEntities = new List<Entities.PurchaseOrderDeliverySchedule>();

                //for (var i = 0; i < lines.Count; i++)
                //{
                //    var line = lines[i];
                //    var detailEntity = detailEntities[i];

                //    var schedules = line.PurchaseOrderDeliveryScheduleRequests ?? new List<PurchaseOrderDeliveryScheduleRequest>();

                //    scheduleEntities.AddRange(schedules.Select(schedule => ToScheduleEntity(schedule, detailEntity.Id)));
                //}

                //if (scheduleEntities.Count > 0) await _schedule.AddRange(scheduleEntities, token);

                return Result<PurchaseOrderDetailDto>.Success(_mapper.Map<PurchaseOrderDetailDto>(entity));
            }, ct);
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Purchase order line {id} was not found.");
        }

        public async Task<List<PurchaseOrderDetailDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<PurchaseOrderDetailDto>>(await _repository.GetAll(ct));

        public async Task<PurchaseOrderDetailDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<PurchaseOrderDetailDto>(entity);
        }

        public async Task<Result<PurchaseOrderDetailDto>> UpdateAsync(ulong id, PurchaseOrderDetailRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<PurchaseOrderDetailDto>.Failure($"Purchase order line {id} was not found.");
            }

            //var existing = await _repository.FirstOrDefault(t => t.Id != id, ct);
            //if (existing is not null)
            //{
            //    return Result<PurchaseOrderDetailDto>.Failure($"Purchase order line '{request.Pono}' already exists.");
            //}

            //var receiptId = (long)id;
            var stored = await _schedule.Where(l => l.PurchaseOrderDetailId == id, ct);

            var lines = request.PurchaseOrderDeliveryScheduleRequests;
            var keptIds = (lines ?? new List<PurchaseOrderDeliveryScheduleRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            // The list replaces the whole set, so an id from another receipt would be edited
            // here and dropped from where it belongs. Reject the payload instead.
            var foreign = keptIds.Where(lineId => stored.All(s => s.Id != lineId)).ToList();
            if (foreign.Count > 0)
            {
                return Result<PurchaseOrderDetailDto>.Failure(
                    $"Line(s) {string.Join(", ", foreign)} do not belong to Purchase order {id}.");
            }

            //_mapper.Map(request, entity);

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                //await _repository.Update(entity, token);

                // A null list means the caller is editing the header only; an empty one means
                // the receipt really has no lines left.
                if (lines is not null)
                {
                    await _schedule.DeleteRange(stored.Where(s => !keptIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in lines.Where(l => l.Id != 0))
                    {
                        var target = stored.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _schedule.Update(target, token);
                    }

                    await _schedule.AddRange(lines.Where(l => l.Id == 0).Select(line => ToScheduleEntity(line, id)).ToList(), token);
                }

                return Result<PurchaseOrderDetailDto>.Success(_mapper.Map<PurchaseOrderDetailDto>(entity));
            }, ct);
        }

        private Entities.PurchaseOrderDeliverySchedule ToScheduleEntity(PurchaseOrderDeliveryScheduleRequest schedule, ulong purchaseOrderDetailId)
        {
            var entity = _mapper.Map<Entities.PurchaseOrderDeliverySchedule>(schedule);
            entity.PurchaseOrderDetailId = purchaseOrderDetailId;

            return entity;
        }
    }

    public class PurchaseOrderDeliveryScheduleService : IPurchaseOrderDeliveryScheduleService
    {
        private readonly IRepository<Entities.PurchaseOrderDeliverySchedule> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public PurchaseOrderDeliveryScheduleService(
            IRepository<Entities.PurchaseOrderDeliverySchedule> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<PurchaseOrderDeliveryScheduleDto>> CreateAsync(PurchaseOrderDeliveryScheduleRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.PurchaseOrderDeliverySchedule>(request);
            await _repository.Add(entity, ct);
            return Result<PurchaseOrderDeliveryScheduleDto>.Success(_mapper.Map<PurchaseOrderDeliveryScheduleDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Purchase order delivery schedule line {id} was not found.");
        }

        public async Task<List<PurchaseOrderDeliveryScheduleDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<PurchaseOrderDeliveryScheduleDto>>(await _repository.GetAll(ct));

        public async Task<PurchaseOrderDeliveryScheduleDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<PurchaseOrderDeliveryScheduleDto>(entity);
        }

        public async Task<Result<PurchaseOrderDeliveryScheduleDto>> UpdateAsync(ulong id, PurchaseOrderDeliveryScheduleRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<PurchaseOrderDeliveryScheduleDto>.Failure($"Purchase order delivery schedule line {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<PurchaseOrderDeliveryScheduleDto>.Success(_mapper.Map<PurchaseOrderDeliveryScheduleDto>(entity));
        }
    }

    public class PurchaseRequestService : IPurchaseRequestService
    {
        private readonly IRepository<Entities.PurchaseRequest> _repository;
        private readonly IRepository<Entities.PurchaseRequestDetail> _detailRepository;

        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public PurchaseRequestService(
            IRepository<Entities.PurchaseRequest> repository,
            IRepository<Entities.PurchaseRequestDetail> detailRepository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _detailRepository = detailRepository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<PurchaseRequestDto>> UpdateStatusAsync(ulong id, PurchaseRequestRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<PurchaseRequestDto>.Failure($"Purchase request {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<PurchaseRequestDto>.Success(_mapper.Map<PurchaseRequestDto>(entity));
        }

        public async Task<Result<PurchaseRequestDto>> CreateAsync(PurchaseRequestRequest request, CancellationToken ct = default)
        {
            var existing = await _repository.FirstOrDefault(t => t.RequestNo == request.RequestNo, ct);
            if (existing is not null)
            {
                return Result<PurchaseRequestDto>.Failure($"Purchase request '{request.RequestNo}' already exists.");
            }

            var entity = _mapper.Map<Entities.PurchaseRequest>(request);
            var lines = request.PurchaseRequestDetails ?? new List<PurchaseRequestDetailRequest>();

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                // Two saves rather than one: the lines need the id the database generates for
                // the receipt, which is only known once the receipt is in.
                await _repository.Add(entity, token);

                // 2. Map + insert Details
                var detailEntities = lines.Select(line => ToLineEntity(line, entity.Id)).ToList();
                await _detailRepository.AddRange(detailEntities, token);

                return Result<PurchaseRequestDto>.Success(_mapper.Map<PurchaseRequestDto>(entity));
            }, ct);
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result.Failure($"Purchase request {id} was not found.");
            }

            //var receiptId = (long)id;
            var lines = await _detailRepository.Where(p => p.PurchaseRequestId == id, ct);

            // The lines belong to this receipt and nothing else, so they go with it instead of
            // blocking the delete — deleting is soft on both, and the pair moves together.
            return await _unitOfWork.ExecuteAsync<Result>(async token =>
            {
                await _detailRepository.DeleteRange(lines, token);
                await _repository.Delete(entity, token);

                return Result.Success();
            }, ct);
        }

        public async Task<List<PurchaseRequestDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<PurchaseRequestDto>>(await _repository.GetAll(ct));


        public async Task<PurchaseRequestDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<PurchaseRequestDto>(entity);
        }

        public async Task<Result<PurchaseRequestDto>> UpdateAsync(ulong id, PurchaseRequestRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<PurchaseRequestDto>.Failure($"Purchase request {id} was not found.");
            }

            var existing = await _repository.FirstOrDefault(t => t.Id != id && t.RequestNo == request.RequestNo, ct);
            if (existing is not null)
            {
                return Result<PurchaseRequestDto>.Failure($"Purchase request '{request.RequestNo}' already exists.");
            }

            //var receiptId = (long)id;
            var stored = await _detailRepository.Where(l => l.PurchaseRequestId == id, ct);
            var lines = request.PurchaseRequestDetails;
            var keptIds = (lines ?? new List<PurchaseRequestDetailRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            // The list replaces the whole set, so an id from another receipt would be edited
            // here and dropped from where it belongs. Reject the payload instead.
            var foreign = keptIds.Where(lineId => stored.All(s => s.Id != lineId)).ToList();
            if (foreign.Count > 0)
            {
                return Result<PurchaseRequestDto>.Failure($"Line(s) {string.Join(", ", foreign)} do not belong to Purchase request {id}.");
            }

            _mapper.Map(request, entity);

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repository.Update(entity, token);

                // A null list means the caller is editing the header only; an empty one means
                // the receipt really has no lines left.
                if (lines is not null)
                {
                    await _detailRepository.DeleteRange(stored.Where(s => !keptIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in lines.Where(l => l.Id != 0))
                    {
                        var target = stored.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _detailRepository.Update(target, token);
                    }

                    await _detailRepository.AddRange(lines.Where(l => l.Id == 0).Select(line => ToLineEntity(line, id)).ToList(), token);
                }

                return Result<PurchaseRequestDto>.Success(_mapper.Map<PurchaseRequestDto>(entity));
            }, ct);
        }

        private Entities.PurchaseRequestDetail ToLineEntity(PurchaseRequestDetailRequest line, ulong purchaseRequestId)
        {
            var entity = _mapper.Map<Entities.PurchaseRequestDetail>(line);
            entity.PurchaseRequestId = purchaseRequestId;
            return entity;
        }


    }

    public class PurchaseRequestDetailService : IPurchaseRequestDetailService
    {
        private readonly IRepository<Entities.PurchaseRequestDetail> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public PurchaseRequestDetailService(
            IRepository<Entities.PurchaseRequestDetail> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<PurchaseRequestDetailDto>> CreateAsync(PurchaseRequestDetailRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.PurchaseRequestDetail>(request);
            await _repository.Add(entity, ct);
            return Result<PurchaseRequestDetailDto>.Success(_mapper.Map<PurchaseRequestDetailDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Purchase request detail {id} was not found.");
        }

        public async Task<List<PurchaseRequestDetailDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<PurchaseRequestDetailDto>>(await _repository.GetAll(ct));
        public async Task<PurchaseRequestDetailDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<PurchaseRequestDetailDto>(entity);
        }

        public async Task<Result<PurchaseRequestDetailDto>> UpdateAsync(ulong id, PurchaseRequestDetailRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<PurchaseRequestDetailDto>.Failure($"Purchase request detail {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<PurchaseRequestDetailDto>.Success(_mapper.Map<PurchaseRequestDetailDto>(entity));
        }
    }
}
