using System.Text;
using System.Text.Json;

namespace OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http;

public class NotificationsHttpFacade : INotificationsHttpFacade
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<NotificationsHttpFacade> _logger;

    public NotificationsHttpFacade(HttpClient httpClient, ILogger<NotificationsHttpFacade> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<bool> CreateInAppNotificationAsync(
        int userId,
        string title,
        string message,
        string type = "service_update",
        string severity = "info")
    {
        try
        {
            var requestBody = new
            {
                userId = userId,
                title = title,
                message = message,
                type = type,
                severity = severity
            };

            var jsonContent = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("/api/v1/notifications/in-app", content);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation(
                    "Successfully created in-app notification for userId={UserId} with title '{Title}'",
                    userId, title);
                return true;
            }

            var errorContent = await response.Content.ReadAsStringAsync();
            _logger.LogWarning(
                "Failed to create in-app notification for userId={UserId}. Status: {StatusCode}, Error: {Error}",
                userId, response.StatusCode, errorContent);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Exception occurred while creating in-app notification for userId={UserId}",
                userId);
            return false;
        }
    }
}
