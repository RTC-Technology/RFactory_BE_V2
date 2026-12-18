using AutoMapper;
using DocumentFormat.OpenXml.Office2010.Excel;
using DocumentFormat.OpenXml.Office2016.Excel;
using DocumentFormat.OpenXml.Spreadsheet;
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
    public class ProductionTaskService: IProductionTaskService
    {
        private readonly IRepository<Entities.ProductionTask> _repo;
        private readonly IRepository<Entities.ProductionTaskAssignment> _assignmentRepo;

        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public ProductionTaskService(
            IRepository<Entities.ProductionTask> repo,
            IRepository<Entities.ProductionTaskAssignment> assignmentRepo,

            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repo = repo;
            _assignmentRepo = assignmentRepo;

            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<ProductionTaskDto>> CreateAsync(ProductionTaskRequest request, CancellationToken ct = default)
        {
            var existing = await _repo.FirstOrDefault(t => t.TaskNo == request.TaskNo, ct);
            if (existing is not null)
            {
                return Result<ProductionTaskDto>.Failure($"Production task '{request.TaskNo}' already exists.");
            }

            var entity = _mapper.Map<Entities.ProductionTask>(request);
            var assignments = request.ProductionTaskAssignments ?? new List<ProductionTaskAssignmentRequest>();

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Add(entity, token);

                // 2. Map + insert Assignments
                await _assignmentRepo.AddRange(assignments.Select(a => ToAssignmentEntity(a, entity.Id)).ToList(), token);

                return Result<ProductionTaskDto>.Success(_mapper.Map<ProductionTaskDto>(entity));
            }, ct);
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result.Failure($"Production task {id} was not found.");
            }

            var assignments = await _assignmentRepo.Where(p => p.ProductionTaskId == id, ct);

            // The lines belong to this receipt and nothing else, so they go with it instead of
            // blocking the delete — deleting is soft on both, and the pair moves together.
            return await _unitOfWork.ExecuteAsync<Result>(async token =>
            {
                await _assignmentRepo.DeleteRange(assignments, token);

                await _repo.Delete(entity, token);
                return Result.Success();
            }, ct);
        }

        public async Task<List<ProductionTaskDto>> GetAllAsync(CancellationToken ct = default)
        => _mapper.Map<List<ProductionTaskDto>>(await _repo.GetAll(ct));

        public async Task<ProductionTaskDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionTaskDto>(entity);
        }

        public async Task<Result<ProductionTaskDto>> UpdateAsync(ulong id, ProductionTaskRequest request, CancellationToken ct = default)
        {
            var entity = await _repo.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionTaskDto>.Failure($"Production task {id} was not found.");
            }

            var existing = await _repo.FirstOrDefault(t => t.Id != id && t.TaskNo == request.TaskNo, ct);
            if (existing is not null)
            {
                return Result<ProductionTaskDto>.Failure($"Production task {request.TaskNo}' already exists.");
            }

            // Validate shift
            var storeds = await _assignmentRepo.Where(l => l.ProductionTaskId == id, ct);
            var assignments = request.ProductionTaskAssignments;
            var keptIds = (assignments ?? new List<ProductionTaskAssignmentRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            var foreigns = keptIds.Where(lineId => storeds.All(s => s.Id != lineId)).ToList();
            if (foreigns.Count > 0)
            {
                return Result<ProductionTaskDto>.Failure($"Item(s) {string.Join(", ", foreigns)} do not belong to Production task {id}.");
            }


            _mapper.Map(request, entity);

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                await _repo.Update(entity, token);

                if (assignments is not null)
                {
                    await _assignmentRepo.DeleteRange(storeds.Where(s => !keptIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in assignments.Where(l => l.Id != 0))
                    {
                        var target = storeds.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _assignmentRepo.Update(target, token);
                    }

                    await _assignmentRepo.AddRange(assignments.Where(l => l.Id == 0).Select(line => ToAssignmentEntity(line, id)).ToList(), token);
                }


                return Result<ProductionTaskDto>.Success(_mapper.Map<ProductionTaskDto>(entity));
            }, ct);
        }

        private Entities.ProductionTaskAssignment ToAssignmentEntity(ProductionTaskAssignmentRequest line, ulong id)
        {
            var entity = _mapper.Map<Entities.ProductionTaskAssignment>(line);
            entity.ProductionTaskId = id;
            return entity;
        }
    }

    public class ProductionTaskAssignmentService : IProductionTaskAssignmentService
    {
        private readonly IRepository<Entities.ProductionTaskAssignment> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public ProductionTaskAssignmentService(
            IRepository<Entities.ProductionTaskAssignment> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<ProductionTaskAssignmentDto>> CreateAsync(ProductionTaskAssignmentRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionTaskAssignment>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionTaskAssignmentDto>.Success(_mapper.Map<ProductionTaskAssignmentDto>(entity));
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production task assignment {id} was not found.");
        }

        public async Task<List<ProductionTaskAssignmentDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionTaskAssignmentDto>>(await _repository.GetAll(ct));
        public async Task<ProductionTaskAssignmentDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionTaskAssignmentDto>(entity);
        }

        public async Task<Result<ProductionTaskAssignmentDto>> UpdateAsync(ulong id, ProductionTaskAssignmentRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionTaskAssignmentDto>.Failure($"Production task assignment {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionTaskAssignmentDto>.Success(_mapper.Map<ProductionTaskAssignmentDto>(entity));
        }
    }
    public class ProductionTaskExecutionService : IProductionTaskExecutionService
    {
        private readonly IRepository<Entities.ProductionTaskExecution> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public ProductionTaskExecutionService(
            IRepository<Entities.ProductionTaskExecution> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<ProductionTaskExecutionDto>> CreateAsync(ProductionTaskExecutionRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionTaskExecution>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionTaskExecutionDto>.Success(_mapper.Map<ProductionTaskExecutionDto>(entity));
        }

        public async Task<Result<List<ProductionTaskExecutionDto>>> CreateRangeAsync(List<ProductionTaskExecutionRequest> requests, CancellationToken ct = default)
        {
            //var executions = _mapper.Map<List<Entities.ProductionTaskExecution>>(requests ?? new List<ProductionTaskExecutionRequest>());
            //await _repository.AddRange(executions, ct);

            //return Result<List<ProductionTaskExecutionDto>>.Success(_mapper.Map<List<ProductionTaskExecutionDto>>(executions));

            var productionTaskId = requests.Select(x => x.ProductionTaskId).ToList();
            var storeds = await _repository.Where(l => productionTaskId.Contains(l.ProductionTaskId), ct);

            var keptIds = (requests ?? new List<ProductionTaskExecutionRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            var foreigns = keptIds.Where(lineId => storeds.All(s => s.Id != lineId)).ToList();
            if (foreigns.Count > 0)
            {
                return Result<List<ProductionTaskExecutionDto>>.Failure(
                    $"Item(s) {string.Join(", ", foreigns)} do not belong to Production task {string.Join(", ", productionTaskId)}.");
            }

            var executions = _mapper.Map<List<Entities.ProductionTaskExecution>>(requests ?? new List<ProductionTaskExecutionRequest>());

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                if (requests is not null)
                {
                    await _repository.DeleteRange(storeds.Where(s => !keptIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in requests.Where(l => l.Id != 0))
                    {
                        var target = storeds.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _repository.Update(target, token);
                    }

                    executions = _mapper.Map<List<Entities.ProductionTaskExecution>>(requests.Where(l => l.Id == 0));

                    await _repository.AddRange(executions, token);
                }


                return Result<List<ProductionTaskExecutionDto>>.Success(_mapper.Map<List<ProductionTaskExecutionDto>>(executions));
            }, ct);
        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production task execution {id} was not found.");
        }

        public async Task<List<ProductionTaskExecutionDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionTaskExecutionDto>>(await _repository.GetAll(ct));
        public async Task<ProductionTaskExecutionDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionTaskExecutionDto>(entity);
        }

        public async Task<Result<ProductionTaskExecutionDto>> UpdateAsync(ulong id, ProductionTaskExecutionRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionTaskExecutionDto>.Failure($"Production task execution {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionTaskExecutionDto>.Success(_mapper.Map<ProductionTaskExecutionDto>(entity));
        }
    }
    public class ProductionTaskResultService : IProductionTaskResultService
    {
        private readonly IRepository<Entities.ProductionTaskResult> _repository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;

        public ProductionTaskResultService(
            IRepository<Entities.ProductionTaskResult> repository,
            IUnitOfWork unitOfWork,
            IMapper mapper)
        {
            _repository = repository;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
        }

        public async Task<Result<ProductionTaskResultDto>> CreateAsync(ProductionTaskResultRequest request, CancellationToken ct = default)
        {
            var entity = _mapper.Map<Entities.ProductionTaskResult>(request);
            await _repository.Add(entity, ct);
            return Result<ProductionTaskResultDto>.Success(_mapper.Map<ProductionTaskResultDto>(entity));
        }

        public async Task<Result<List<ProductionTaskResultDto>>> CreateRangeAsync(List<ProductionTaskResultRequest> requests, CancellationToken ct = default)
        {
            //var results = _mapper.Map<List<Entities.ProductionTaskResult>>(requests ?? new List<ProductionTaskResultRequest>());
            //await _repository.AddRange(results, ct);

            //return Result<List<ProductionTaskResultDto>>.Success(_mapper.Map<List<ProductionTaskResultDto>>(results));

            var productionTaskAssignmentIds = requests.Select(x => x.ProductionTaskAssignmentId).ToList();
            var storeds = await _repository.Where(l => productionTaskAssignmentIds.Contains(l.ProductionTaskAssignmentId), ct);

            var keptIds = (requests ?? new List<ProductionTaskResultRequest>())
                .Where(line => line.Id != 0)
                .Select(line => line.Id)
                .ToHashSet();

            var foreigns = keptIds.Where(lineId => storeds.All(s => s.Id != lineId)).ToList();
            if (foreigns.Count > 0)
            {
                return Result<List<ProductionTaskResultDto>>.Failure(
                    $"Item(s) {string.Join(", ", foreigns)} do not belong to Production task assignment {string.Join(", ", productionTaskAssignmentIds)}.");
            }

            var results = _mapper.Map<List<Entities.ProductionTaskResult>>(requests ?? new List<ProductionTaskResultRequest>());

            return await _unitOfWork.ExecuteAsync(async token =>
            {
                if (requests is not null)
                {
                    await _repository.DeleteRange(storeds.Where(s => !keptIds.Contains(s.Id)).ToList(), token);

                    foreach (var line in requests.Where(l => l.Id != 0))
                    {
                        var target = storeds.First(s => s.Id == line.Id);
                        _mapper.Map(line, target);
                        await _repository.Update(target, token);
                    }

                    results = _mapper.Map<List<Entities.ProductionTaskResult>>(requests.Where(l => l.Id == 0));

                    await _repository.AddRange(results, token);
                }


                return Result<List<ProductionTaskResultDto>>.Success(_mapper.Map<List<ProductionTaskResultDto>>(results));
            }, ct);

        }

        public async Task<Result> DeleteAsync(ulong id, CancellationToken ct = default)
        {
            var deleted = await _repository.DeleteById(id, ct);
            return deleted ? Result.Success() : Result.Failure($"Production task result {id} was not found.");
        }

        public async Task<List<ProductionTaskResultDto>> GetAllAsync(CancellationToken ct = default)
         => _mapper.Map<List<ProductionTaskResultDto>>(await _repository.GetAll(ct));
        public async Task<ProductionTaskResultDto?> GetByIdAsync(ulong id, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            return entity is null ? null : _mapper.Map<ProductionTaskResultDto>(entity);
        }

        public async Task<Result<ProductionTaskResultDto>> UpdateAsync(ulong id, ProductionTaskResultRequest request, CancellationToken ct = default)
        {
            var entity = await _repository.GetById(id, ct);
            if (entity is null)
            {
                return Result<ProductionTaskResultDto>.Failure($"Production task result {id} was not found.");
            }

            _mapper.Map(request, entity);
            await _repository.Update(entity, ct);
            return Result<ProductionTaskResultDto>.Success(_mapper.Map<ProductionTaskResultDto>(entity));
        }
    }
}
