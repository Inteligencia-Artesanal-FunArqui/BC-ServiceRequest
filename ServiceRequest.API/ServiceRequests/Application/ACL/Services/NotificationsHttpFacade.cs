using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services;

/// <summary>
/// HTTP Facade for communicating with Notifications Service
/// </summary>
public class NotificationsHttpFacade : INotificationsContextFacade
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<NotificationsHttpFacade> _logger;

    public NotificationsHttpFacade(HttpClient httpClient, ILogger<NotificationsHttpFacade> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task SendServiceRequestCreatedEmailAsync(
        string to,
        string recipientName,
        int serviceRequestId,
        string equipmentName)
    {
        try
        {
            _logger.LogInformation(
                "Sending service request created email to {Email} for request {ServiceRequestId}",
                to,
                serviceRequestId);

            var subject = "New Service Request Created";
            var body = $"Hello {recipientName},\n\n" +
                       $"Your service request #{serviceRequestId} for equipment '{equipmentName}' has been created successfully.\n\n" +
                       $"We will notify you when a technician is assigned.\n\n" +
                       $"Best regards,\n" +
                       $"OsitoPolar Team";

            await SendEmailAsync(to, subject, body, false);

            _logger.LogInformation(
                "Service request created email sent successfully to {Email}",
                to);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send service request created email to {Email}",
                to);
            // Don't throw - email is not critical
        }
    }

    public async Task SendTechnicianAssignedEmailAsync(
        string to,
        string recipientName,
        int serviceRequestId,
        string technicianName)
    {
        try
        {
            _logger.LogInformation(
                "Sending technician assigned email to {Email} for request {ServiceRequestId}",
                to,
                serviceRequestId);

            var subject = "Technician Assigned to Your Service Request";
            var body = $"Hello {recipientName},\n\n" +
                       $"Good news! Technician {technicianName} has been assigned to your service request #{serviceRequestId}.\n\n" +
                       $"They will contact you shortly to schedule the service.\n\n" +
                       $"Best regards,\n" +
                       $"OsitoPolar Team";

            await SendEmailAsync(to, subject, body, false);

            _logger.LogInformation(
                "Technician assigned email sent successfully to {Email}",
                to);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send technician assigned email to {Email}",
                to);
            // Don't throw - email is not critical
        }
    }

    public async Task SendStatusChangedEmailAsync(
        string to,
        string recipientName,
        int serviceRequestId,
        string newStatus)
    {
        try
        {
            _logger.LogInformation(
                "Sending status changed email to {Email} for request {ServiceRequestId} - new status: {Status}",
                to,
                serviceRequestId,
                newStatus);

            var subject = "Service Request Status Update";
            var body = $"Hello {recipientName},\n\n" +
                       $"The status of your service request #{serviceRequestId} has been updated to: {newStatus}.\n\n" +
                       $"Best regards,\n" +
                       $"OsitoPolar Team";

            await SendEmailAsync(to, subject, body, false);

            _logger.LogInformation(
                "Status changed email sent successfully to {Email}",
                to);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to send status changed email to {Email}",
                to);
            // Don't throw - email is not critical
        }
    }

    public async Task SendEmailAsync(string to, string subject, string body, bool isHtml = false)
    {
        try
        {
            _logger.LogInformation("Sending email to {Email} with subject: {Subject}", to, subject);

            var request = new SendEmailRequest(
                To: to,
                Subject: subject,
                Body: body,
                IsHtml: isHtml
            );

            var content = new StringContent(
                JsonSerializer.Serialize(request),
                Encoding.UTF8,
                "application/json");

            var response = await _httpClient.PostAsync("/api/v1/notifications/emails", content);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.LogWarning(
                    "Failed to send email: {StatusCode} - {Error}",
                    response.StatusCode,
                    error);
            }
            else
            {
                _logger.LogInformation("Email sent successfully to {Email}", to);
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Failed to send email to {Email}", to);
            // Don't throw - email is not critical for the main flow
        }
    }
}

// Request DTOs for HTTP communication with Notifications Service
internal record SendEmailRequest(
    string To,
    string Subject,
    string Body,
    bool IsHtml
);
