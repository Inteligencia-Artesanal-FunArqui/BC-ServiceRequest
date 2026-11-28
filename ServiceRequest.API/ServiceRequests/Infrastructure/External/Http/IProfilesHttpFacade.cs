namespace OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http;

/// <summary>
/// HTTP Facade for communicating with the Profiles microservice.
/// </summary>
public interface IProfilesHttpFacade
{
    /// <summary>
    /// Fetch the company name for a provider by their ID.
    /// </summary>
    /// <param name="providerId">The provider profile ID</param>
    /// <returns>The company name, or null if not found</returns>
    Task<string?> FetchProviderCompanyNameAsync(int providerId);
}
