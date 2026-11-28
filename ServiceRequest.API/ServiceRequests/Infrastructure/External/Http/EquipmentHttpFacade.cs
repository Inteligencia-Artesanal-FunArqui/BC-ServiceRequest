using OsitoPolar.Shared.Caching;
namespace OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http;

public class EquipmentHttpFacade : IEquipmentHttpFacade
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

    public Task<bool> EquipmentExistsAsync(int equipmentId) =>
        LookupCache.Cached(_lookups, $"EquipmentHttpFacade:EquipmentExistsAsync:{equipmentId}", () => EquipmentExistsAsyncCore(equipmentId));

    private async Task<bool> EquipmentExistsAsyncCore(int equipmentId)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/equipments/{equipmentId}");

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation(
                    "Equipment exists check successful for equipmentId={EquipmentId}",
                    equipmentId);
                return true;
            }

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogWarning(
                    "Equipment not found for equipmentId={EquipmentId}",
                    equipmentId);
                return false;
            }

            _logger.LogWarning(
                "Unexpected status code when checking equipment existence for equipmentId={EquipmentId}. Status: {StatusCode}",
                equipmentId, response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Exception occurred while checking equipment existence for equipmentId={EquipmentId}",
                equipmentId);
            return false;
        }
    }
}
