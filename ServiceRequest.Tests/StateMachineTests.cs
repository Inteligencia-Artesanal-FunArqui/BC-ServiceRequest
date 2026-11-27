using MassTransit;
using MassTransit.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.ServiceRequests.Service.Application.EventHandlers;
using OsitoPolar.ServiceRequests.Service.Application.Internal.CommandServices;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;
using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;
using OsitoPolar.ServiceRequests.Service.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Domain.Services;
using OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http;
using OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Exceptions;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Model;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Inbox;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Persistence.EFC.Repositories;
using Xunit;
using static OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects.EServiceRequestStatus;

namespace ServiceRequest.Tests;

public class StateMachineTests : IAsyncLifetime
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private ServiceProvider _sp = null!;
    private ITestHarness _harness = null!;

    public async Task InitializeAsync()
    {
        _conn.Open();
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddDbContext<ServiceRequestsDbContext>(o => o.UseSqlite(_conn));
        s.AddScoped<DbContext>(p => p.GetRequiredService<ServiceRequestsDbContext>());
        s.AddScoped<IServiceRequestRepository, ServiceRequestRepository>();
        s.AddScoped<IUnitOfWork, UnitOfWork>();
        s.AddScoped<IInbox, EfInbox>();
        s.AddSingleton<INotificationsHttpFacade, FakeNotifications>();
        s.AddSingleton<IProfilesHttpFacade, FakeProfiles>();
        s.AddSingleton<IEquipmentHttpFacade, FakeEquipment>();
        s.AddScoped<IServiceRequestCommandService, ServiceRequestCommandService>();
        s.AddMassTransitTestHarness(x => x.AddConsumer<WorkOrderCompletedEventConsumer>());
        _sp = s.BuildServiceProvider(true);
        using (var scope = _sp.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ServiceRequestsDbContext>().Database.EnsureCreatedAsync();
        _harness = _sp.GetRequiredService<ITestHarness>();
        await _harness.Start();
    }

    public async Task DisposeAsync()
    {
        await _harness.Stop();
        await _sp.DisposeAsync();
        _conn.Dispose();
    }

    private sealed class FakeNotifications : INotificationsHttpFacade
    {
        public Task<bool> CreateInAppNotificationAsync(int userId, string title, string message, string type = "service_update", string severity = "info") => Task.FromResult(true);
    }
    private sealed class FakeProfiles : IProfilesHttpFacade
    {
        public Task<string?> FetchProviderCompanyNameAsync(int providerId) => Task.FromResult<string?>("ACME");
    }
    private sealed class FakeEquipment : IEquipmentHttpFacade
    {
        public Task<bool> EquipmentExistsAsync(int equipmentId) => Task.FromResult(true);
    }

    private static ServiceRequestsDbContext NewCtx(SqliteConnection c) =>
        new(new DbContextOptionsBuilder<ServiceRequestsDbContext>().UseSqlite(c).Options);

    private async Task<int> SeedPending()
    {
        using var db = NewCtx(_conn);
        var sr = new OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest(
            "t", "d", "i", clientId: 4, companyId: 0, equipmentId: 5, serviceType: EServiceType.CorrectiveMaintenance);
        db.Add(sr);
        await db.SaveChangesAsync();
        return sr.Id;
    }

    [Theory]
    [InlineData(Pending, Accepted)]
    [InlineData(Pending, Rejected)]
    [InlineData(Pending, Cancelled)]
    [InlineData(Accepted, InProgress)]
    [InlineData(Accepted, Resolved)]
    [InlineData(Accepted, Cancelled)]
    [InlineData(InProgress, Resolved)]
    [InlineData(InProgress, Cancelled)]
    public void LegalTransitions(EServiceRequestStatus from, EServiceRequestStatus to) =>
        Assert.True(OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest.CanTransition(from, to));

    [Theory]
    [InlineData(Resolved, Pending)]
    [InlineData(Resolved, Cancelled)]
    [InlineData(Cancelled, Accepted)]
    [InlineData(Rejected, Accepted)]
    [InlineData(Pending, Resolved)]
    [InlineData(Pending, InProgress)]
    [InlineData(InProgress, Accepted)]
    public void IllegalTransitions(EServiceRequestStatus from, EServiceRequestStatus to) =>
        Assert.False(OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest.CanTransition(from, to));

    [Fact]
    public async Task UpdateStatus_Illegal_ThrowsDomainException_SameStatusNoOp()
    {
        var id = await SeedPending();
        using var db = NewCtx(_conn);
        var sr = await db.Set<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest>().FirstAsync(x => x.Id == id);
        sr.UpdateStatus(Pending); // no-op
        Assert.Throws<InvalidStatusTransitionException>(() => sr.UpdateStatus(Resolved));
    }

    [Fact]
    public async Task Accept_SameProviderTwice_IsIdempotent_OneEvent()
    {
        var id = await SeedPending();
        for (var i = 0; i < 2; i++)
        {
            using var scope = _sp.CreateScope();
            var r = await scope.ServiceProvider.GetRequiredService<IServiceRequestCommandService>().Handle(new AcceptServiceRequestCommand(id, 3));
            Assert.NotNull(r);
        }
        Assert.Equal(1, await _harness.Published.SelectAsync<ServiceRequestAcceptedEvent>().Count());
    }

    [Fact]
    public async Task Accept_SecondProvider_Loses()
    {
        var id = await SeedPending();
        using var s1 = _sp.CreateScope();
        using var s2 = _sp.CreateScope();
        Assert.NotNull(await s1.ServiceProvider.GetRequiredService<IServiceRequestCommandService>().Handle(new AcceptServiceRequestCommand(id, 3)));
        Assert.Null(await s2.ServiceProvider.GetRequiredService<IServiceRequestCommandService>().Handle(new AcceptServiceRequestCommand(id, 9)));
    }

    [Fact]
    public async Task TwoConcurrentAccepts_ExactlyOneSucceeds()
    {
        var id = await SeedPending();
        using var a = NewCtx(_conn);
        using var b = NewCtx(_conn);
        var sa = await a.Set<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest>().FirstAsync(x => x.Id == id);
        var sb = await b.Set<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest>().FirstAsync(x => x.Id == id);
        sa.AcceptByProvider(3);
        sb.AcceptByProvider(9);
        await a.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
    }

    [Fact]
    public async Task ConcurrentAcceptThroughService_LoserGetsNull_NoEvent()
    {
        var id = await SeedPending();
        // loser loads first, winner commits, then loser saves -> concurrency conflict -> null
        using var loserScope = _sp.CreateScope();
        var repo = loserScope.ServiceProvider.GetRequiredService<IServiceRequestRepository>();
        var stale = await repo.FindByIdAsync(id);
        using (var winner = _sp.CreateScope())
            Assert.NotNull(await winner.ServiceProvider.GetRequiredService<IServiceRequestCommandService>().Handle(new AcceptServiceRequestCommand(id, 3)));
        var svc = new ServiceRequestCommandService(new StaleRepo(repo, stale!), loserScope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            new FakeNotifications(), new FakeProfiles(), new FakeEquipment(), loserScope.ServiceProvider.GetRequiredService<IPublishEndpoint>());
        Assert.Null(await svc.Handle(new AcceptServiceRequestCommand(id, 9)));
        Assert.Equal(1, await _harness.Published.SelectAsync<ServiceRequestAcceptedEvent>().Count());
    }

    private sealed class StaleRepo(IServiceRequestRepository inner, OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest stale) : IServiceRequestRepository
    {
        public Task<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest?> FindByIdAsync(int id) => Task.FromResult<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest?>(stale);
        public Task AddAsync(OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest e) => inner.AddAsync(e);
        public void Update(OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest e) => inner.Update(e);
        public void Remove(OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest e) => inner.Remove(e);
        public Task<IEnumerable<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest>> ListAsync() => inner.ListAsync();
        public Task<IEnumerable<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest>> FindByStatusAsync(EServiceRequestStatus s) => inner.FindByStatusAsync(s);
        public Task<IEnumerable<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest>> FindByEquipmentIdAsync(int e) => inner.FindByEquipmentIdAsync(e);
        public Task<IEnumerable<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest>> FindByAssignedTechnicianIdAsync(int t) => inner.FindByAssignedTechnicianIdAsync(t);
        public Task<bool> ExistsByOrderNumberAsync(string o) => inner.ExistsByOrderNumberAsync(o);
    }

    [Fact]
    public async Task WorkOrderCompleted_DeliveredTwice_ResolvesOnce_AndRecordsInbox()
    {
        var id = await SeedPending();
        using (var scope = _sp.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IServiceRequestCommandService>().Handle(new AcceptServiceRequestCommand(id, 3));
        var ev = new WorkOrderCompletedEvent { WorkOrderId = 1, ServiceRequestId = id, FinalStatus = "Resolved" };
        await _harness.Bus.Publish(ev);
        await _harness.Bus.Publish(ev);
        for (var i = 0; i < 50; i++)
        {
            var n = 0;
            await foreach (var _ in _harness.Consumed.SelectAsync<WorkOrderCompletedEvent>()) n++;
            if (n >= 2) { await Task.Delay(150); break; }
            await Task.Delay(100);
        }
        using var db = NewCtx(_conn);
        Assert.Equal(Resolved, (await db.Set<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest>().FirstAsync(x => x.Id == id)).Status);
        Assert.Equal(1, await db.Set<ProcessedMessage>().CountAsync(m => m.Consumer == "WorkOrderCompleted"));
    }

    [Fact]
    public async Task Controller_MapsIllegalTransitionTo409()
    {
        var c = new ServiceRequestsController(new ThrowingService(new InvalidStatusTransitionException("ServiceRequest", "Resolved", "Cancelled")),
            null!, null!, null!, null!, NullLogger<ServiceRequestsController>.Instance);
        var http = new DefaultHttpContext();
        http.Items["User"] = new User(1, "", "") { Role = "owner" };
        c.ControllerContext = new ControllerContext { HttpContext = http };
        var r = await c.UpdateServiceRequestStatus(1, new UpdateServiceRequestStatusResource("cancelled"));
        Assert.Equal(409, (r as ObjectResult)?.StatusCode);
    }

    private sealed class ThrowingService(Exception ex) : IServiceRequestCommandService
    {
        public Task<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest?> Handle(CreateServiceRequestCommand c) => throw ex;
        public Task<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest?> Handle(UpdateServiceRequestCommand c) => throw ex;
        public Task<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest?> Handle(AssignTechnicianToServiceRequestCommand c) => throw ex;
        public Task<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest?> Handle(AddCustomerFeedbackToServiceRequestCommand c) => throw ex;
        public Task<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest?> Handle(RejectServiceRequestCommand c) => throw ex;
        public Task<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest?> Handle(CancelServiceRequestCommand c) => throw ex;
        public Task<OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest?> Handle(AcceptServiceRequestCommand c) => throw ex;
    }
}
