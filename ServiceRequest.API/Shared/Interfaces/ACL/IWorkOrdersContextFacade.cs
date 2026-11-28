namespace OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;

/// <summary>
/// Facade for communicating with WorkOrders Service via HTTP
/// </summary>
public interface IWorkOrdersContextFacade
{
    /// <summary>
    /// Creates a new work order in the WorkOrders service
    /// </summary>
    /// <param name="serviceRequestId">The service request ID</param>
    /// <param name="technicianId">The technician ID to assign</param>
    /// <param name="equipmentId">The equipment ID</param>
    /// <param name="description">Work order description</param>
    /// <param name="scheduledDate">Scheduled date for the work</param>
    /// <returns>The created work order ID</returns>
    Task<int> CreateWorkOrderAsync(
        int serviceRequestId,
        int technicianId,
        int equipmentId,
        string description,
        DateTime scheduledDate);

    /// <summary>
    /// Gets work order details by service request ID
    /// </summary>
    /// <param name="serviceRequestId">The service request ID</param>
    /// <returns>Work order DTO, or null if not found</returns>
    Task<WorkOrderDto?> GetWorkOrderByServiceRequestIdAsync(int serviceRequestId);
}

/// <summary>
/// DTO for Work Order data
/// </summary>
public record WorkOrderDto(
    int Id,
    int ServiceRequestId,
    int TechnicianId,
    int EquipmentId,
    string Status,
    DateTime ScheduledDate
);
