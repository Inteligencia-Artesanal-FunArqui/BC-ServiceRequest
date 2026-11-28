using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Model;
using Xunit;

namespace ServiceRequest.Tests;

public class IdentityTests
{
    private static ServiceRequestsController Controller(int callerId, string role)
    {
        var c = new ServiceRequestsController(null!, null!, null!, null!, null!,
            NullLogger<ServiceRequestsController>.Instance);
        var http = new DefaultHttpContext();
        http.Items["User"] = new User(callerId, "", "") { Role = role };
        c.ControllerContext = new ControllerContext { HttpContext = http };
        return c;
    }

    [Fact]
    public async Task Create_WithOtherReportedByUserId_Returns403()
    {
        var resource = new CreateServiceRequestResource("t", "d", "i", 1, 1, 1, "s", 6, "p", "u", false, null, "t", "a");
        var r = await Controller(5, "owner").CreateServiceRequest(resource);
        Assert.Equal(403, Assert.IsType<ObjectResult>(r).StatusCode);
    }

    [Fact]
    public async Task Marketplace_WithOtherUserId_Returns403()
    {
        var r = await Controller(5, "provider").GetMarketplaceServiceRequests(6);
        Assert.Equal(403, Assert.IsType<ObjectResult>(r).StatusCode);
    }

    [Fact]
    public async Task Accept_WithOtherUserId_Returns403()
    {
        var r = await Controller(5, "provider").AcceptServiceRequest(1, new AcceptServiceRequestResource { UserId = 6 });
        Assert.Equal(403, Assert.IsType<ObjectResult>(r).StatusCode);
    }
}
