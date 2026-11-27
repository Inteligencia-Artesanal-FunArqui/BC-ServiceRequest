using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ProfilesFacade = OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.ProfilesHttpFacade;

namespace ServiceRequest.Tests;

/// <summary>Profiles serves providers at /api/v1/profiles/providers (there is no renter-providers route; it 404s).</summary>
public class ProfilesRoutesTests
{
    private sealed class Recorder : HttpMessageHandler
    {
        public List<string> Paths = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Paths.Add(request.RequestUri!.AbsolutePath);
            var ok = request.RequestUri.AbsolutePath.StartsWith("/api/v1/profiles/providers/by-user/");
            return Task.FromResult(ok
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"id\":9,\"userId\":3,\"companyName\":\"c\",\"contactName\":\"n\",\"email\":\"e\"}", System.Text.Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private static ProfilesFacade Facade(Recorder r) =>
        new(new HttpClient(r) { BaseAddress = new Uri("http://profiles") }, NullLogger<ProfilesFacade>.Instance);

    [Fact]
    public async Task ProviderLookups_UseProvidersRoute()
    {
        var r = new Recorder();
        var f = Facade(r);
        Assert.Equal(9, await f.FetchRenterProviderIdByUserId(3));
        Assert.True(await f.IsUserARenterProvider(3));
        Assert.All(r.Paths, p => Assert.Equal("/api/v1/profiles/providers/by-user/3", p));
    }
}
