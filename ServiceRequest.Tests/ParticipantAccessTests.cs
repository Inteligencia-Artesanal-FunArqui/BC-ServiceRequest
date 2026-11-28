using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Queries;
using OsitoPolar.ServiceRequests.Service.Domain.Services;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Model;
using Xunit;
using ProfilesFacade = OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.ProfilesHttpFacade;
using SR = OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates.ServiceRequest;

namespace ServiceRequest.Tests;

/// <summary>Found by the B7 integration run: any authenticated owner could read another owner's service request by id.</summary>
public class ParticipantAccessTests
{
    // user 10 -> owner 1, user 11 -> owner 2, user 20 -> provider 7
    private sealed class Profiles : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var p = request.RequestUri!.AbsolutePath;
            string? body = p switch
            {
                "/api/v1/profiles/owners/by-user/10" => "{\"id\":1,\"userId\":10}",
                "/api/v1/profiles/owners/by-user/11" => "{\"id\":2,\"userId\":11}",
                "/api/v1/profiles/providers/by-user/20" => "{\"id\":7,\"userId\":20}",
                _ => null
            };
            return Task.FromResult(body == null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") });
        }
    }

    private sealed class Query(SR sr) : IServiceRequestQueryService
    {
        public Task<SR?> Handle(GetServiceRequestByIdQuery q) => Task.FromResult<SR?>(sr);
        public Task<IEnumerable<SR>> Handle(GetAllServiceRequestsQuery q) => Task.FromResult<IEnumerable<SR>>(new[] { sr });
        public Task<IEnumerable<SR>> Handle(GetServiceRequestsByStatusQuery q) => Task.FromResult<IEnumerable<SR>>(new[] { sr });
        public Task<IEnumerable<SR>> Handle(GetServiceRequestsByEquipmentIdQuery q) => Task.FromResult<IEnumerable<SR>>(new[] { sr });
    }

    private static SR Pending() => new("t", "d", "i", clientId: 1, companyId: 0, equipmentId: 5,
        serviceType: OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects.EServiceType.Diagnostic);

    private static ServiceRequestsController Controller(int callerId, string role)
    {
        var facade = new ProfilesFacade(new HttpClient(new Profiles()) { BaseAddress = new Uri("http://profiles") }, NullLogger<ProfilesFacade>.Instance);
        var c = new ServiceRequestsController(null!, new Query(Pending()), null!, facade, null!, NullLogger<ServiceRequestsController>.Instance);
        var http = new DefaultHttpContext();
        http.Items["User"] = new User(callerId, "", "") { Role = role };
        c.ControllerContext = new ControllerContext { HttpContext = http };
        return c;
    }

    [Fact] public async Task GetById_RequestingOwner_Ok() =>
        Assert.IsType<OkObjectResult>(await Controller(10, "owner").GetServiceRequestById(1));

    [Fact] public async Task GetById_OtherOwner_Returns403() =>
        Assert.Equal(403, Assert.IsType<ObjectResult>(await Controller(11, "owner").GetServiceRequestById(1)).StatusCode);

    [Fact] public async Task GetById_ProviderSeesPendingMarketplaceRequest() =>
        Assert.IsType<OkObjectResult>(await Controller(20, "provider").GetServiceRequestById(1));

    [Fact] public async Task GetById_Admin_Ok() =>
        Assert.IsType<OkObjectResult>(await Controller(99, "admin").GetServiceRequestById(1));

    [Fact] public async Task ByEquipment_OtherOwner_GetsNothing()
    {
        var ok = Assert.IsType<OkObjectResult>(await Controller(11, "owner").GetServiceRequestsByEquipment(5));
        Assert.Empty(Assert.IsAssignableFrom<System.Collections.IEnumerable>(ok.Value!).Cast<object>());
    }
}
