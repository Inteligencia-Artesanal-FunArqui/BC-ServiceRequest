namespace OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;

/// <summary>
/// Facade for communicating with Profiles Service via HTTP
/// </summary>
public interface IProfilesContextFacade
{
    /// <summary>
    /// Checks if a user has an Owner profile
    /// </summary>
    /// <param name="userId">The user ID to check</param>
    /// <returns>True if user is an owner, false otherwise</returns>
    Task<bool> IsUserAnOwner(int userId);

    /// <summary>
    /// Gets the Owner profile ID for a given user
    /// </summary>
    /// <param name="userId">The user ID</param>
    /// <returns>The owner ID, or 0 if not found</returns>
    Task<int> FetchOwnerIdByUserId(int userId);

    /// <summary>
    /// Gets owner details by owner ID
    /// </summary>
    /// <param name="ownerId">The owner ID</param>
    /// <returns>Owner DTO with details, or null if not found</returns>
    Task<OwnerDto?> GetOwnerByIdAsync(int ownerId);

    /// <summary>
    /// Checks if a user has a RenterProvider profile
    /// </summary>
    /// <param name="userId">The user ID to check</param>
    /// <returns>True if user is a renter/provider, false otherwise</returns>
    Task<bool> IsUserARenterProvider(int userId);

    /// <summary>
    /// Gets the RenterProvider profile ID for a given user
    /// </summary>
    /// <param name="userId">The user ID</param>
    /// <returns>The provider ID, or 0 if not found</returns>
    Task<int> FetchRenterProviderIdByUserId(int userId);
}

/// <summary>
/// DTO for Owner profile data
/// </summary>
public record OwnerDto(
    int Id,
    int UserId,
    string Name,
    string Email,
    string PhoneNumber
);

/// <summary>
/// DTO for RenterProvider profile data
/// </summary>
public record RenterProviderDto(
    int Id,
    int UserId,
    string Name,
    string Email,
    string PhoneNumber,
    string CompanyName
);
