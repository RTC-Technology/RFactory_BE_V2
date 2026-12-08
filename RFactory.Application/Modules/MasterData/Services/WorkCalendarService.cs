using AutoMapper;
using RFactory.Application.Modules.MasterData.DTOs;
using RFactory.Application.Modules.Production.DTOs;
using RFactory.Application.Modules.PurchaseOrder.DTOs;
using RFactory.Infrastructure.Persistence;
using RFactory.Shared.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Entities = RFactory.Infrastructure.Entities;

namespace RFactory.Application.Modules.MasterData.Services
{
    public class WorkCalendarService : IWorkCalendarService
    {
        private readonly IRepository<Entities.WorkCalendar> _repo;
        private readonly IRepository<Entities.WorkCalendarShift> _shiftRepo;
        private readonly IRepository<Entities.WorkCalendarException> _exceptionRepo;
        private readonly IRepository<Entities.WorkCalendarAssignment> _assignmentRepo;

        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public WorkCalendarService(
            IRepository<Entities.WorkCalendar> repo,
            IRepository<Entities.WorkCalendarShift> shiftRepo,
            IRepository<Entities.WorkCalendarException> exceptionRepo,
            IRepository<Entities.WorkCalendarAssignment> assignmentRepo,

            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repo = repo;
            _shiftRepo = shiftRepo;
            _exceptionRepo = exceptionRepo;
            _assignmentRepo = assignmentRepo;

            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<WorkCalendarDto>> CreateAsync(WorkCalendarRequest request, CancellationToken ct = default)
        {
            var existing = await _repo.FirstOrDefault(t => t.CalendarCode == request.CalendarCode, ct);
            if (existing is not null)
            {
                return Result<WorkCalendarDto>.Failure($"Work calendar '{request.CalendarCode}' already exists.");
            }

            var entity = _mapper.Map<Entities.WorkCalendar>(request);
            var shifts = request.WorkCalendarShifts ?? new List<WorkCalendarShiftRequest>();
            var exceptions = request.WorkCalendarExceptions ?? new List<WorkCalendarExceptionRequest>();
            var assignments = request.WorkCalendarAssignments ?? new List<WorkCalendarAssignmentRequest>();

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Add(entity, token);

                // 2. Map + insert Details
                await _shiftRepo.AddRange(shifts.Select(shift => ToShiftEntity(shift, entity.Id)).ToList(), token);
                await _exceptionRepo.AddRange(exceptions.Select(exception => ToExceptionEntity(exception, entity.Id)).ToList(), token);
                await _assignmentRepo.AddRange(assignments.Select(assignment => ToAssignmentEntity(assignment, entity.Id)).ToList(), token);

                return Result<WorkCalendarDto>.Success(_mapper.Map<WorkCalendarDto>(entity));
            }, ct);
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result.Failure($"Work calendar {id} was not found.");
            }

            var shifts = await _shiftRepo.Where(p => p.WorkCalendarId == id, ct);
            var exceptions = await _exceptionRepo.Where(p => p.WorkCalendarId == id, ct);
            var assignments = await _assignmentRepo.Where(p => p.WorkCalendarId == id, ct);

            // The lines belong to this receipt and nothing else, so they go with it instead of
            // blocking the delete — deleting is soft on both, and the pair moves together.
            return await _unitOfWork.ExecuteAsync<Result>(async token =>
            {
                await _shiftRepo.DeleteRange(shifts, token);
                await _exceptionRepo.DeleteRange(exceptions, token);
                await _assignmentRepo.DeleteRange(assignments, token);

                await _repo.Delete(entity, token);
                return Result.Success();
            }, ct);
        }

        public async Task<List<WorkCalendarDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<WorkCalendarDto>>(await _repo.GetAll(ct));

        public async Task<WorkCalendarDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            return entity is null ? null : _mapper.Map<WorkCalendarDto>(entity);
        }

        public async Task<Result<WorkCalendarDto>> UpdateAsync(ulong id, WorkCalendarRequest request, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result<WorkCalendarDto>.Failure($"Work calendar {id} was not found.");
            }

            var existing = await _repo.FirstOrDefault(t => t.Id != id && t.CalendarCode == request.CalendarCode, ct);
            if (existing is not null)
            {
                return Result<WorkCalendarDto>.Failure($"Work calendar {request.CalendarCode}' already exists.");
            }

            // Validate shift
            var storedShifts = await _shiftRepo.Where(l => l.WorkCalendarId == id, ct);
            var shifts = request.WorkCalendarShifts;
            var keptShiftIds = (shifts ?? new List<WorkCalendarShiftRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            var foreignShifts = keptShiftIds.Where(lineId => storedShifts.All(s => s.Id != lineId)).ToList();
            if (foreignShifts.Count > 0)
            {
                return Result<WorkCalendarDto>.Failure($"Item(s) {string.Join(", ", foreignShifts)} do not belong to Work calendar {id}.");
            }

            // Validate exception
            var storedExceptions = await _exceptionRepo.Where(l => l.WorkCalendarId == id, ct);
            var exceptions = request.WorkCalendarExceptions;
            var keptExceptionIds = (exceptions ?? new List<WorkCalendarExceptionRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            var foreignExceptions = keptExceptionIds.Where(lineId => storedExceptions.All(s => s.Id != lineId)).ToList();
            if (foreignExceptions.Count > 0)
            {
                return Result<WorkCalendarDto>.Failure($"Item(s) {string.Join(", ", foreignExceptions)} do not belong to Work calendar {id}.");
            }
            // Validate assignment
            var storedAssignments = await _assignmentRepo.Where(l => l.WorkCalendarId == id, ct);
            var assignments = request.WorkCalendarAssignments;
            var keptAssignmentIds = (assignments ?? new List<WorkCalendarAssignmentRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            var foreignAssignments = keptAssignmentIds.Where(lineId => storedAssignments.All(s => s.Id != lineId)).ToList();
            if (foreignAssignments.Count > 0)
            {
                return Result<WorkCalendarDto>.Failure($"Item(s) {string.Join(", ", foreignAssignments)} do not belong to Work calendar {id}.");
            }

            _mapper.Map(request, entity);

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Update(entity, token);

                //Update shifts
                if (shifts is not null)
                {
                    await _shiftRepo.DeleteRange(storedShifts.Where(s => !keptShiftIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in shifts.Where(l => l.Id != 0))
                    {
                        var target = storedShifts.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _shiftRepo.Update(target, token);
                    }

                    await _shiftRepo.AddRange(shifts.Where(l => l.Id == 0).Select(line => ToShiftEntity(line, id)).ToList(), token);
                }

                //Update exceptions
                if (exceptions is not null)
                {
                    await _exceptionRepo.DeleteRange(storedExceptions.Where(s => !keptExceptionIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in exceptions.Where(l => l.Id != 0))
                    {
                        var target = storedExceptions.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _exceptionRepo.Update(target, token);
                    }

                    await _exceptionRepo.AddRange(exceptions.Where(l => l.Id == 0).Select(line => ToExceptionEntity(line, id)).ToList(), token);
                }
                //Update assignments
                if (assignments is not null)
                {
                    await _assignmentRepo.DeleteRange(storedAssignments.Where(s => !keptAssignmentIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in assignments.Where(l => l.Id != 0))
                    {
                        var target = storedAssignments.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _assignmentRepo.Update(target, token);
                    }

                    await _assignmentRepo.AddRange(assignments.Where(l => l.Id == 0).Select(line => ToAssignmentEntity(line, id)).ToList(), token);
                }


                return Result<WorkCalendarDto>.Success(_mapper.Map<WorkCalendarDto>(entity));
            }, ct);
        }

        private Entities.WorkCalendarShift ToShiftEntity(WorkCalendarShiftRequest line, ulong id)
        {
            var entity = _mapper.Map<Entities.WorkCalendarShift>(line);
            entity.WorkCalendarId = id;
            return entity;
        }
        private Entities.WorkCalendarException ToExceptionEntity(WorkCalendarExceptionRequest line, ulong id)
        {
            var entity = _mapper.Map<Entities.WorkCalendarException>(line);
            entity.WorkCalendarId = id;
            return entity;
        }
        private Entities.WorkCalendarAssignment ToAssignmentEntity(WorkCalendarAssignmentRequest line, ulong id)
        {
            var entity = _mapper.Map<Entities.WorkCalendarAssignment>(line);
            entity.WorkCalendarId = id;
            return entity;
        }
    }

    public class WorkCalendarShiftService : IWorkCalendarShiftService
    {
        private readonly IRepository<Entities.WorkCalendarShift> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public WorkCalendarShiftService(
            IRepository<Entities.WorkCalendarShift> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<WorkCalendarShiftDto>> CreateAsync(WorkCalendarShiftRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.WorkCalendarShift>(request);
            await _repository.Add(entity, ct);
            return Result<WorkCalendarShiftDto>.Success(_mapper.Map<WorkCalendarShiftDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Work calendar shift {id} was not found.");
        }

        public async Task<List<WorkCalendarShiftDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<WorkCalendarShiftDto>>(await _repository.GetAll(ct));
        public async Task<WorkCalendarShiftDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<WorkCalendarShiftDto>(entity);
        }

        public async Task<Result<WorkCalendarShiftDto>> UpdateAsync(ulong id, WorkCalendarShiftRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<WorkCalendarShiftDto>.Failure($"Work calendar shift {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<WorkCalendarShiftDto>.Success(_mapper.Map<WorkCalendarShiftDto>(entity));
        }
    }
    public class WorkCalendarExceptionService : IWorkCalendarExceptionService
    {
        private readonly IRepository<Entities.WorkCalendarException> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public WorkCalendarExceptionService(
            IRepository<Entities.WorkCalendarException> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<WorkCalendarExceptionDto>> CreateAsync(WorkCalendarExceptionRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.WorkCalendarException>(request);
            await _repository.Add(entity, ct);
            return Result<WorkCalendarExceptionDto>.Success(_mapper.Map<WorkCalendarExceptionDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Work calendar exception {id} was not found.");
        }

        public async Task<List<WorkCalendarExceptionDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<WorkCalendarExceptionDto>>(await _repository.GetAll(ct));
        public async Task<WorkCalendarExceptionDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<WorkCalendarExceptionDto>(entity);
        }

        public async Task<Result<WorkCalendarExceptionDto>> UpdateAsync(ulong id, WorkCalendarExceptionRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<WorkCalendarExceptionDto>.Failure($"Work calendar exception {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<WorkCalendarExceptionDto>.Success(_mapper.Map<WorkCalendarExceptionDto>(entity));
        }
    }

    public class WorkCalendarExceptionShiftService : IWorkCalendarExceptionShiftService
    {
        private readonly IRepository<Entities.WorkCalendarExceptionShift> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public WorkCalendarExceptionShiftService(
            IRepository<Entities.WorkCalendarExceptionShift> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<WorkCalendarExceptionShiftDto>> CreateAsync(WorkCalendarExceptionShiftRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.WorkCalendarExceptionShift>(request);
            await _repository.Add(entity, ct);
            return Result<WorkCalendarExceptionShiftDto>.Success(_mapper.Map<WorkCalendarExceptionShiftDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Work calendar exception shift {id} was not found.");
        }

        public async Task<List<WorkCalendarExceptionShiftDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<WorkCalendarExceptionShiftDto>>(await _repository.GetAll(ct));
        public async Task<WorkCalendarExceptionShiftDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<WorkCalendarExceptionShiftDto>(entity);
        }

        public async Task<Result<WorkCalendarExceptionShiftDto>> UpdateAsync(ulong id, WorkCalendarExceptionShiftRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<WorkCalendarExceptionShiftDto>.Failure($"Work calendar exception shift {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<WorkCalendarExceptionShiftDto>.Success(_mapper.Map<WorkCalendarExceptionShiftDto>(entity));
        }
    }

    public class WorkCalendarAssignmentService : IWorkCalendarAssignmentService
    {
        private readonly IRepository<Entities.WorkCalendarAssignment> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public WorkCalendarAssignmentService(
            IRepository<Entities.WorkCalendarAssignment> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<WorkCalendarAssignmentDto>> CreateAsync(WorkCalendarAssignmentRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.WorkCalendarAssignment>(request);
            await _repository.Add(entity, ct);
            return Result<WorkCalendarAssignmentDto>.Success(_mapper.Map<WorkCalendarAssignmentDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Work calendar assignment {id} was not found.");
        }

        public async Task<List<WorkCalendarAssignmentDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<WorkCalendarAssignmentDto>>(await _repository.GetAll(ct));
        public async Task<WorkCalendarAssignmentDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<WorkCalendarAssignmentDto>(entity);
        }

        public async Task<Result<WorkCalendarAssignmentDto>> UpdateAsync(ulong id, WorkCalendarAssignmentRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<WorkCalendarAssignmentDto>.Failure($"Work calendar assignment {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<WorkCalendarAssignmentDto>.Success(_mapper.Map<WorkCalendarAssignmentDto>(entity));
        }
    }
}
