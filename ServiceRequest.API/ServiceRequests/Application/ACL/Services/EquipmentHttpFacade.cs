using OsitoPolar.Shared.Caching;
using System.Net.Http.Json;
using OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services;

/// <summary>
/// HTTP Facade for communicating with Equipment Service
/// Replaces direct database access with HTTP API calls
/// </summary>
public class EquipmentHttpFacade : IEquipmentContextFacade
{
    private readonly LookupCache? _lookups;
    private readonly HttpClient _httpClient;
    private readonly ILogger<EquipmentHttpFacade> _logger;

    public EquipmentHttpFacade(HttpClient httpClient, ILogger<EquipmentHttpFacade> logger, LookupCache? lookups = null)
    {
        _lookups = lookups;
        _httpClient = httpClient;
        _logger = logger;
    }

    public Task<bool> EquipmentExists(int equipmentId) =>
        LookupCache.Cached(_lookups, $"EquipmentHttpFacade:EquipmentExists:{equipmentId}", () => EquipmentExistsCore(equipmentId));

    private async Task<bool> EquipmentExistsCore(int equipmentId)
    {
        try
        {
            _logger.LogInformation("Checking if equipment {EquipmentId} exists", equipmentId);

            var response = await _httpClient.GetAsync($"/api/v1/equipments/{equipmentId}");

            var exists = response.IsSuccessStatusCode;
            _logger.LogInformation("Equipment {EquipmentId} exists: {Exists}", equipmentId, exists);
            return exists;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to check if equipment {EquipmentId} exists", equipmentId);
            return false;
        }
    }

    public Task<bool> IsEquipmentOwnedBy(int equipmentId, int ownerId) =>
        LookupCache.Cached(_lookups, $"EquipmentHttpFacade:IsEquipmentOwnedBy:{equipmentId}:{ownerId}", () => IsEquipmentOwnedByCore(equipmentId, ownerId));

    private async Task<bool> IsEquipmentOwnedByCore(int equipmentId, int ownerId)
    {
        try
        {
            _logger.LogInformation(
                "Checking if equipment {EquipmentId} is owned by owner {OwnerId}",
                equipmentId,
                ownerId);

            var response = await _httpClient.GetAsync($"/api/v1/equipments/{equipmentId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogWarning("Equipment {EquipmentId} not found", equipmentId);
                return false;
            }

            response.EnsureSuccessStatusCode();
            var equipment = await response.Content.ReadFromJsonAsync<EquipmentResponse>();

            if (equipment == null)
            {
                _logger.LogWarning("Failed to deserialize equipment {EquipmentId}", equipmentId);
                return false;
            }

            var isOwned = equipment.OwnerId == ownerId;
            _logger.LogInformation(
                "Equipment {EquipmentId} owned by {OwnerId}: {IsOwned}",
                equipmentId,
                ownerId,
                isOwned);

            return isOwned;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "Failed to check ownership of equipment {EquipmentId} by owner {OwnerId}",
                equipmentId,
                ownerId);
            return false;
        }
    }

    public async Task<IEnumerable<int>> FetchEquipmentIdsByOwnerId(int ownerId)
    {
        try
        {
            _logger.LogInformation("Fetching equipment IDs for owner {OwnerId}", ownerId);

            var response = await _httpClient.GetAsync($"/api/v1/equipments/owners/{ownerId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogInformation("No equipment found for owner {OwnerId}", ownerId);
                return Enumerable.Empty<int>();
            }

            response.EnsureSuccessStatusCode();
            var equipmentList = await response.Content.ReadFromJsonAsync<List<EquipmentResponse>>();

            if (equipmentList == null || !equipmentList.Any())
            {
                _logger.LogInformation("No equipment found for owner {OwnerId}", ownerId);
                return Enumerable.Empty<int>();
            }

            var equipmentIds = equipmentList.Select(e => e.Id).ToList();
            _logger.LogInformation(
                "Found {Count} equipment items for owner {OwnerId}",
                equipmentIds.Count,
                ownerId);

            return equipmentIds;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch equipment IDs for owner {OwnerId}", ownerId);
            return Enumerable.Empty<int>();
        }
    }

    public async Task<EquipmentDto?> GetEquipmentByIdAsync(int equipmentId)
    {
        try
        {
            _logger.LogInformation("Fetching equipment details for {EquipmentId}", equipmentId);

            var response = await _httpClient.GetAsync($"/api/v1/equipments/{equipmentId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            var equipment = await response.Content.ReadFromJsonAsync<EquipmentResponse>();

            if (equipment == null)
            {
                return null;
            }

            return new EquipmentDto(
                equipment.Id,
                equipment.OwnerId,
                equipment.Name,
                equipment.Type,
                equipment.Status,
                equipment.SerialNumber
            );
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch equipment {EquipmentId}", equipmentId);
            return null;
        }
    }
}

// Response DTOs for HTTP communication with Equipment Service
internal record EquipmentResponse(
    int Id,
    int OwnerId,
    string Name,
    string Type,
    string Status,
    string SerialNumber
);
