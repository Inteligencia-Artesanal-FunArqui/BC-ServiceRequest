using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using OsitoPolar.ServiceRequests.Service.Application.Internal.QueryServices;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;
using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;
using OsitoPolar.ServiceRequests.Service.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Domain.Services;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Model;
using OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;
using Xunit;
using SR = OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest;

namespace ServiceRequest.Tests;

public class ContractEndpointsTests
{
    private class FakeRepo : IServiceRequestRepository
    {
        public List<SR> Items = new();
        public Task AddAsync(SR e) { Items.Add(e); return Task.CompletedTask; }
        public Task<SR?> FindByIdAsync(int id) => Task.FromResult(Items.FirstOrDefault(x => x.Id == id));
        public void Update(SR e) { }
        public void Remove(SR e) => Items.Remove(e);
        public Task<IEnumerable<SR>> ListAsync() => Task.FromResult<IEnumerable<SR>>(Items.ToList());
        public Task<IEnumerable<SR>> FindByStatusAsync(EServiceRequestStatus s) => Task.FromResult(Items.Where(x => x.Status == s));
        public Task<IEnumerable<SR>> FindByEquipmentIdAsync(int id) => Task.FromResult(Items.Where(x => x.EquipmentId == id));
        public Task<IEnumerable<SR>> FindByAssignedTechnicianIdAsync(int id) => Task.FromResult(Items.Where(x => x.AssignedTechnicianId == id));
        public Task<bool> ExistsByOrderNumberAsync(string o) => Task.FromResult(false);
    }

    private class FakeCommands : IServiceRequestCommandService
    {
        private readonly FakeRepo _repo;
        public FakeCommands(FakeRepo repo) => _repo = repo;
        public Task<SR?> Handle(CreateServiceRequestCommand c) => throw new NotImplementedException();
        public Task<SR?> Handle(UpdateServiceRequestCommand c) => throw new NotImplementedException();
        public Task<SR?> Handle(AssignTechnicianToServiceRequestCommand c) => throw new NotImplementedException();
        public Task<SR?> Handle(AddCustomerFeedbackToServiceRequestCommand c) => throw new NotImplementedException();
        public Task<SR?> Handle(AcceptServiceRequestCommand c) => throw new NotImplementedException();
        public async Task<SR?> Handle(RejectServiceRequestCommand c) { var r = await _repo.FindByIdAsync(c.ServiceRequestId); r?.Reject(); return r; }
        public async Task<SR?> Handle(CancelServiceRequestCommand c) { var r = await _repo.FindByIdAsync(c.ServiceRequestId); r?.Cancel(); return r; }
    }

    private class FakeProfiles : IProfilesContextFacade
    {
        public Dictionary<int, int> Owners = new();      // userId -> ownerId
        public Dictionary<int, int> Providers = new();   // userId -> providerId
        public Task<bool> IsUserAnOwner(int u) => Task.FromResult(Owners.ContainsKey(u));
        public Task<int> FetchOwnerIdByUserId(int u) => Task.FromResult(Owners.GetValueOrDefault(u));
        public Task<OwnerDto?> GetOwnerByIdAsync(int o) => Task.FromResult<OwnerDto?>(null);
        public Task<bool> IsUserARenterProvider(int u) => Task.FromResult(Providers.ContainsKey(u));
        public Task<int> FetchRenterProviderIdByUserId(int u) => Task.FromResult(Providers.GetValueOrDefault(u));
    }

    private static SR Make(FakeRepo repo, int id, int clientId, int companyId, int equipmentId = 1, EServiceRequestStatus? status = null)
    {
        var sr = new SR("t", "description", "i", clientId, companyId, equipmentId, EServiceType.Diagnostic);
        typeof(SR).GetProperty("Id")!.SetValue(sr, id);
        if (status == EServiceRequestStatus.Accepted) sr.AcceptByProvider(companyId == 0 ? 9 : companyId);
        repo.Items.Add(sr);
        return sr;
    }

    private static ServiceRequestsController Controller(FakeRepo repo, FakeProfiles profiles, int callerId, string role)
    {
        var c = new ServiceRequestsController(new FakeCommands(repo), new ServiceRequestQueryService(repo), repo, profiles, null!,
            NullLogger<ServiceRequestsController>.Instance);
        var http = new DefaultHttpContext();
        http.Items["User"] = new User(callerId, "", "") { Role = role };
        c.ControllerContext = new ControllerContext { HttpContext = http };
        return c;
    }

    private static (FakeRepo, FakeProfiles) World()
    {
        var repo = new FakeRepo();
        Make(repo, 1, clientId: 10, companyId: 0);
        Make(repo, 2, clientId: 11, companyId: 0);
        Make(repo, 3, clientId: 10, companyId: 7, equipmentId: 2, status: EServiceRequestStatus.Accepted);
        var profiles = new FakeProfiles();
        profiles.Owners[100] = 10;
        profiles.Owners[101] = 11;
        profiles.Providers[200] = 7;
        return (repo, profiles);
    }

    private static T Body<T>(IActionResult r) => Assert.IsType<T>(Assert.IsType<OkObjectResult>(r).Value);

    [Fact]
    public async Task List_Owner_SeesOnlyOwnRequests_WithTotalHeader()
    {
        var (repo, profiles) = World();
        var c = Controller(repo, profiles, 100, "owner");
        var r = await c.GetAllServiceRequests(null, null, null, null);
        var list = Body<List<ServiceRequestResource>>(r);
        Assert.Equal(new[] { 1, 3 }, list.Select(x => x.Id).OrderBy(x => x));
        Assert.Equal("2", c.Response.Headers["X-Total-Count"].ToString());
    }

    [Fact]
    public async Task List_Provider_SeesAssignedPlusMarketplace()
    {
        var (repo, profiles) = World();
        var list = Body<List<ServiceRequestResource>>(await Controller(repo, profiles, 200, "provider").GetAllServiceRequests(null, null, null, null));
        Assert.Equal(new[] { 1, 2, 3 }, list.Select(x => x.Id).OrderBy(x => x));
    }

    [Fact]
    public async Task List_UnknownProfile_ReturnsEmpty_NotEverything()
    {
        var (repo, profiles) = World();
        var list = Body<List<ServiceRequestResource>>(await Controller(repo, profiles, 999, "owner").GetAllServiceRequests(null, null, null, null));
        Assert.Empty(list);
    }

    [Fact]
    public async Task List_FiltersByStatusSnakeCase_AndEquipment()
    {
        var (repo, profiles) = World();
        var c = Controller(repo, profiles, 1, "admin");
        var accepted = Body<List<ServiceRequestResource>>(await c.GetAllServiceRequests("accepted", null, null, null));
        Assert.Single(accepted);
        var byEquipment = Body<List<ServiceRequestResource>>(await c.GetAllServiceRequests(null, 2, null, null));
        Assert.Equal(3, byEquipment.Single().Id);
        Assert.Equal(3, Body<List<ServiceRequestResource>>(await c.GetAllServiceRequests(null, null, 1, 3)).Count);
        Assert.Single(Body<List<ServiceRequestResource>>(await c.GetAllServiceRequests(null, null, 2, 2)));
    }

    [Fact]
    public async Task Resource_UsesSnakeCaseStatusAndExposesTechnician()
    {
        var (repo, profiles) = World();
        var sr = repo.Items[0];
        sr.AcceptByProvider(7);
        sr.UpdateStatus(EServiceRequestStatus.InProgress);
        var list = Body<List<ServiceRequestResource>>(await Controller(repo, profiles, 1, "admin").GetAllServiceRequests("in_progress", null, null, null));
        Assert.Equal("in_progress", list.Single().Status);
        Assert.Equal("medium", list.Single().Priority);
        Assert.Equal("normal", list.Single().Urgency);
        Assert.Null(list.Single().AssignedTechnicianId);
    }

    [Fact]
    public async Task Delete_ByOwner_WhenPending_SoftCancels()
    {
        var (repo, profiles) = World();
        var r = await Controller(repo, profiles, 100, "owner").DeleteServiceRequest(1);
        Assert.Equal("cancelled", Body<ServiceRequestResource>(r).Status);
        Assert.Contains(repo.Items, x => x.Id == 1);
    }

    [Fact]
    public async Task Delete_ByAnotherOwner_Returns403()
    {
        var (repo, profiles) = World();
        var r = await Controller(repo, profiles, 101, "owner").DeleteServiceRequest(1);
        Assert.Equal(403, Assert.IsType<ObjectResult>(r).StatusCode);
    }

    [Fact]
    public async Task Delete_WhenNotPending_Returns409()
    {
        var (repo, profiles) = World();
        var r = await Controller(repo, profiles, 100, "owner").DeleteServiceRequest(3);
        Assert.Equal(409, Assert.IsType<ObjectResult>(r).StatusCode);
    }

    [Fact]
    public async Task Delete_Unknown_Returns404()
    {
        var (repo, profiles) = World();
        var r = await Controller(repo, profiles, 100, "owner").DeleteServiceRequest(99);
        Assert.Equal(404, Assert.IsType<ObjectResult>(r).StatusCode);
    }

    [Fact]
    public async Task Cancel_ByOwner_Works_ByOtherOwner_403()
    {
        var (repo, profiles) = World();
        Assert.Equal(403, Assert.IsType<ObjectResult>(await Controller(repo, profiles, 101, "owner").CancelServiceRequest(1)).StatusCode);
        Assert.Equal("cancelled", Body<ServiceRequestResource>(await Controller(repo, profiles, 100, "owner").CancelServiceRequest(1)).Status);
    }

    [Fact]
    public async Task Reject_ByProvider_Works()
    {
        var (repo, profiles) = World();
        Assert.Equal("rejected", Body<ServiceRequestResource>(await Controller(repo, profiles, 200, "provider").RejectServiceRequest(2)).Status);
    }

    [Theory]
    [InlineData("AssignTechnician", "{serviceRequestId:int}/assign-technician")]
    [InlineData("RejectServiceRequest", "{serviceRequestId:int}/reject")]
    [InlineData("CancelServiceRequest", "{serviceRequestId:int}/cancel")]
    [InlineData("DeleteServiceRequest", "{serviceRequestId:int}")]
    public void Routes_Exist(string action, string template)
    {
        var m = typeof(ServiceRequestsController).GetMethod(action)!;
        var templates = m.GetCustomAttributes<HttpMethodAttribute>().Select(a => a.Template);
        Assert.Contains(template, templates);
    }
}
