namespace OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http;

/// <summary>
/// HTTP Facade for communicating with the Equipment microservice.
/// </summary>
public interface IEquipmentHttpFacade
{
    /// <summary>
    /// Check if equipment exists by ID.
    /// </summary>
    /// <param name="equipmentId">The equipment ID</param>
    /// <returns>True if equipment exists, false otherwise</returns>
    Task<bool> EquipmentExistsAsync(int equipmentId);
}
