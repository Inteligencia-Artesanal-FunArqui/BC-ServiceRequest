namespace OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;

/// <summary>
/// Facade for communicating with Equipment Service via HTTP
/// </summary>
public interface IEquipmentContextFacade
{
    /// <summary>
    /// Checks if equipment exists in the system
    /// </summary>
    /// <param name="equipmentId">The equipment ID to check</param>
    /// <returns>True if equipment exists, false otherwise</returns>
    Task<bool> EquipmentExists(int equipmentId);

    /// <summary>
    /// Verifies if a piece of equipment is owned by a specific owner
    /// </summary>
    /// <param name="equipmentId">The equipment ID</param>
    /// <param name="ownerId">The owner ID</param>
    /// <returns>True if the equipment belongs to the owner, false otherwise</returns>
    Task<bool> IsEquipmentOwnedBy(int equipmentId, int ownerId);

    /// <summary>
    /// Gets all equipment IDs belonging to a specific owner
    /// </summary>
    /// <param name="ownerId">The owner ID</param>
    /// <returns>List of equipment IDs owned by the owner</returns>
    Task<IEnumerable<int>> FetchEquipmentIdsByOwnerId(int ownerId);

    /// <summary>
    /// Gets equipment details by ID
    /// </summary>
    /// <param name="equipmentId">The equipment ID</param>
    /// <returns>Equipment DTO with details, or null if not found</returns>
    Task<EquipmentDto?> GetEquipmentByIdAsync(int equipmentId);
}

/// <summary>
/// DTO for Equipment data
/// </summary>
public record EquipmentDto(
    int Id,
    int OwnerId,
    string Name,
    string Type,
    string Status,
    string SerialNumber
);
