using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http;
using Xunit;
using AclFacade = OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.EquipmentHttpFacade;

namespace ServiceRequest.Tests;

/// <summary>The Equipment service serves /api/v1/equipments (plural); the old singular route 404s.</summary>
public class EquipmentRoutesTests
{
    private sealed class Recorder : HttpMessageHandler
    {
        public List<string> Paths = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Paths.Add(request.RequestUri!.AbsolutePath);
            var body = request.RequestUri.AbsolutePath.Contains("/owners/")
                ? "[{\"id\":4,\"ownerId\":7,\"name\":\"n\",\"type\":\"t\",\"status\":\"s\",\"serialNumber\":\"x\"}]"
                : "{\"id\":4,\"ownerId\":7,\"name\":\"n\",\"type\":\"t\",\"status\":\"s\",\"serialNumber\":\"x\"}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") });
        }
    }

    private static HttpClient Client(Recorder r) => new(r) { BaseAddress = new Uri("http://equipment") };

    [Fact]
    public async Task AclFacade_UsesPluralRoutes()
    {
        var r = new Recorder();
        var f = new AclFacade(Client(r), NullLogger<AclFacade>.Instance);
        Assert.True(await f.EquipmentExists(4));
        Assert.True(await f.IsEquipmentOwnedBy(4, 7));
        Assert.Equal(new[] { 4 }, (await f.FetchEquipmentIdsByOwnerId(7)).ToArray());
        Assert.NotNull(await f.GetEquipmentByIdAsync(4));
        Assert.All(r.Paths, p => Assert.StartsWith("/api/v1/equipments/", p));
        Assert.Contains("/api/v1/equipments/owners/7", r.Paths);
    }

    [Fact]
    public async Task InfrastructureFacade_UsesPluralRoute()
    {
        var r = new Recorder();
        var f = new EquipmentHttpFacade(Client(r), NullLogger<EquipmentHttpFacade>.Instance);
        Assert.True(await f.EquipmentExistsAsync(4));
        Assert.Equal("/api/v1/equipments/4", r.Paths.Single());
    }
}
