using System.Text.Json;

namespace OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http;

public class ProfilesHttpFacade : IProfilesHttpFacade
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ProfilesHttpFacade> _logger;

    public ProfilesHttpFacade(HttpClient httpClient, ILogger<ProfilesHttpFacade> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<string?> FetchProviderCompanyNameAsync(int providerId)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/profiles/providers/{providerId}");

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                var provider = JsonSerializer.Deserialize<ProviderResponse>(content, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                _logger.LogInformation(
                    "Successfully fetched provider company name for providerId={ProviderId}: {CompanyName}",
                    providerId, provider?.CompanyName);

                return provider?.CompanyName;
            }

            _logger.LogWarning(
                "Failed to fetch provider info for providerId={ProviderId}. Status: {StatusCode}",
                providerId, response.StatusCode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Exception occurred while fetching provider info for providerId={ProviderId}",
                providerId);
            return null;
        }
    }

    private record ProviderResponse(string CompanyName);
}
