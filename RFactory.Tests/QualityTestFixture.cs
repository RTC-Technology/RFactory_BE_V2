using System;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using RFactory.Application.Extensions;
using RFactory.Infrastructure.Data;
using RFactory.Infrastructure.Data.Interceptors;
using RFactory.Infrastructure.Persistence;
using RFactory.Shared.Abstractions;

namespace RFactory.Tests;

internal sealed class FakeUser : IUser
{
    public string? Id => "1";
    public string? UserName => "tester";
    public bool IsAdmin => true;
}

internal sealed class TestScope : IDisposable
{
    public RFactoryContext Context { get; }
    public IMapper Mapper { get; }
    public IUnitOfWork UnitOfWork { get; }

    public TestScope(string? dbName = null)
    {
        var options = new DbContextOptionsBuilder<RFactoryContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .AddInterceptors(new AuditableEntityInterceptor(new FakeUser(), TimeProvider.System))
            .Options;

        Context = new RFactoryContext(options);
        UnitOfWork = new UnitOfWork(Context);

        var mapperCfg = new MapperConfiguration(cfg =>
        {
            cfg.AddMaps(typeof(DependencyInjection).Assembly);
        });
        Mapper = mapperCfg.CreateMapper();
    }

    public IRepository<T> Repo<T>() where T : class => new GenericRepository<T>(Context);

    public void Dispose() => Context.Dispose();
}
