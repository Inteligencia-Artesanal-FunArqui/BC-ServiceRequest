namespace OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;

/// <summary>
/// Facade for communicating with Notifications Service via HTTP
/// </summary>
public interface INotificationsContextFacade
{
    /// <summary>
    /// Sends an email notification about a new service request
    /// </summary>
    /// <param name="to">Recipient email address</param>
    /// <param name="recipientName">Recipient name</param>
    /// <param name="serviceRequestId">Service request ID</param>
    /// <param name="equipmentName">Equipment name</param>
    /// <returns>Task</returns>
    Task SendServiceRequestCreatedEmailAsync(
        string to,
        string recipientName,
        int serviceRequestId,
        string equipmentName);

    /// <summary>
    /// Sends an email notification when a technician is assigned
    /// </summary>
    /// <param name="to">Recipient email address</param>
    /// <param name="recipientName">Recipient name</param>
    /// <param name="serviceRequestId">Service request ID</param>
    /// <param name="technicianName">Technician name</param>
    /// <returns>Task</returns>
    Task SendTechnicianAssignedEmailAsync(
        string to,
        string recipientName,
        int serviceRequestId,
        string technicianName);

    /// <summary>
    /// Sends an email notification when a service request status changes
    /// </summary>
    /// <param name="to">Recipient email address</param>
    /// <param name="recipientName">Recipient name</param>
    /// <param name="serviceRequestId">Service request ID</param>
    /// <param name="newStatus">New status</param>
    /// <returns>Task</returns>
    Task SendStatusChangedEmailAsync(
        string to,
        string recipientName,
        int serviceRequestId,
        string newStatus);

    /// <summary>
    /// Sends a generic email
    /// </summary>
    /// <param name="to">Recipient email</param>
    /// <param name="subject">Email subject</param>
    /// <param name="body">Email body</param>
    /// <param name="isHtml">Whether body is HTML</param>
    /// <returns>Task</returns>
    Task SendEmailAsync(
        string to,
        string subject,
        string body,
        bool isHtml = false);
}
