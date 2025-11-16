namespace OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http;

/// <summary>
/// HTTP Facade for communicating with the Notifications microservice.
/// </summary>
public interface INotificationsHttpFacade
{
    /// <summary>
    /// Create an in-app notification for a user.
    /// </summary>
    /// <param name="userId">The user ID to notify</param>
    /// <param name="title">Notification title</param>
    /// <param name="message">Notification message</param>
    /// <param name="type">Notification type (e.g., "service_update", "equipment_alert")</param>
    /// <param name="severity">Severity level (e.g., "info", "warning", "success")</param>
    /// <returns>True if notification was created successfully</returns>
    Task<bool> CreateInAppNotificationAsync(
        int userId,
        string title,
        string message,
        string type = "service_update",
        string severity = "info");
}
