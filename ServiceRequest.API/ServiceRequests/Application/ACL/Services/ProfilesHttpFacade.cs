using OsitoPolar.Shared.Caching;
using System.Net.Http.Json;
using OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services;

/// <summary>
/// HTTP Facade for communicating with Profiles Service
/// Replaces direct database access with HTTP API calls
/// </summary>
public class ProfilesHttpFacade : IProfilesContextFacade
{
    private readonly LookupCache? _lookups;
    private readonly HttpClient _httpClient;
    private readonly ILogger<ProfilesHttpFacade> _logger;

    public ProfilesHttpFacade(HttpClient httpClient, ILogger<ProfilesHttpFacade> logger, LookupCache? lookups = null)
    {
        _lookups = lookups;
        _httpClient = httpClient;
        _logger = logger;
    }

    public Task<bool> IsUserAnOwner(int userId) =>
        LookupCache.Cached(_lookups, $"ProfilesHttpFacade:IsUserAnOwner:{userId}", () => IsUserAnOwnerCore(userId));

    private async Task<bool> IsUserAnOwnerCore(int userId)
    {
        try
        {
            _logger.LogInformation("Checking if user {UserId} is an owner", userId);

            var response = await _httpClient.GetAsync($"/api/v1/profiles/owners/by-user/{userId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogInformation("User {UserId} is not an owner", userId);
                return false;
            }

            response.EnsureSuccessStatusCode();
            _logger.LogInformation("User {UserId} is an owner", userId);
            return true;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to check if user {UserId} is an owner", userId);
            return false;
        }
    }

    public Task<int> FetchOwnerIdByUserId(int userId) =>
        LookupCache.Cached(_lookups, $"ProfilesHttpFacade:FetchOwnerIdByUserId:{userId}", () => FetchOwnerIdByUserIdCore(userId));

    private async Task<int> FetchOwnerIdByUserIdCore(int userId)
    {
        try
        {
            _logger.LogInformation("Fetching owner ID for user {UserId}", userId);

            var response = await _httpClient.GetAsync($"/api/v1/profiles/owners/by-user/{userId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogWarning("Owner not found for user {UserId}", userId);
                return 0;
            }

            response.EnsureSuccessStatusCode();
            var owner = await response.Content.ReadFromJsonAsync<OwnerResponse>();

            if (owner == null)
            {
                _logger.LogWarning("Failed to deserialize owner for user {UserId}", userId);
                return 0;
            }

            _logger.LogInformation("Found owner ID {OwnerId} for user {UserId}", owner.Id, userId);
            return owner.Id;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch owner ID for user {UserId}", userId);
            return 0;
        }
    }

    public async Task<OwnerDto?> GetOwnerByIdAsync(int ownerId)
    {
        try
        {
            _logger.LogInformation("Fetching owner details for owner {OwnerId}", ownerId);

            var response = await _httpClient.GetAsync($"/api/v1/profiles/owners/{ownerId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            var owner = await response.Content.ReadFromJsonAsync<OwnerResponse>();

            if (owner == null)
            {
                return null;
            }

            return new OwnerDto(
                owner.Id,
                owner.UserId,
                owner.Name,
                owner.Email,
                owner.PhoneNumber
            );
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch owner {OwnerId}", ownerId);
            return null;
        }
    }

    public Task<bool> IsUserARenterProvider(int userId) =>
        LookupCache.Cached(_lookups, $"ProfilesHttpFacade:IsUserARenterProvider:{userId}", () => IsUserARenterProviderCore(userId));

    private async Task<bool> IsUserARenterProviderCore(int userId)
    {
        try
        {
            _logger.LogInformation("Checking if user {UserId} is a renter/provider", userId);

            var response = await _httpClient.GetAsync($"/api/v1/profiles/renter-providers/by-user/{userId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogInformation("User {UserId} is not a renter/provider", userId);
                return false;
            }

            response.EnsureSuccessStatusCode();
            _logger.LogInformation("User {UserId} is a renter/provider", userId);
            return true;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to check if user {UserId} is a renter/provider", userId);
            return false;
        }
    }

    public Task<int> FetchRenterProviderIdByUserId(int userId) =>
        LookupCache.Cached(_lookups, $"ProfilesHttpFacade:FetchRenterProviderIdByUserId:{userId}", () => FetchRenterProviderIdByUserIdCore(userId));

    private async Task<int> FetchRenterProviderIdByUserIdCore(int userId)
    {
        try
        {
            _logger.LogInformation("Fetching renter/provider ID for user {UserId}", userId);

            var response = await _httpClient.GetAsync($"/api/v1/profiles/renter-providers/by-user/{userId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogWarning("Renter/Provider not found for user {UserId}", userId);
                return 0;
            }

            response.EnsureSuccessStatusCode();
            var provider = await response.Content.ReadFromJsonAsync<RenterProviderResponse>();

            if (provider == null)
            {
                _logger.LogWarning("Failed to deserialize provider for user {UserId}", userId);
                return 0;
            }

            _logger.LogInformation("Found provider ID {ProviderId} for user {UserId}", provider.Id, userId);
            return provider.Id;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch provider ID for user {UserId}", userId);
            return 0;
        }
    }
}

// Response DTOs for HTTP communication with Profiles Service
internal record OwnerResponse(
    int Id,
    int UserId,
    string Name,
    string Email,
    string PhoneNumber
);

internal record RenterProviderResponse(
    int Id,
    int UserId,
    string Name,
    string Email,
    string PhoneNumber,
    string CompanyName
);
