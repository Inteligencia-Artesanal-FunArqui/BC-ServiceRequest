using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;

namespace OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services;

/// <summary>
/// HTTP Facade for communicating with WorkOrders Service
/// </summary>
public class WorkOrdersHttpFacade : IWorkOrdersContextFacade
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<WorkOrdersHttpFacade> _logger;

    public WorkOrdersHttpFacade(HttpClient httpClient, ILogger<WorkOrdersHttpFacade> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<int> CreateWorkOrderAsync(
        int serviceRequestId,
        int technicianId,
        int equipmentId,
        string description,
        DateTime scheduledDate)
    {
        try
        {
            _logger.LogInformation(
                "Creating work order for service request {ServiceRequestId} with technician {TechnicianId}",
                serviceRequestId,
                technicianId);

            var request = new CreateWorkOrderRequest(
                ServiceRequestId: serviceRequestId,
                TechnicianId: technicianId,
                EquipmentId: equipmentId,
                Description: description,
                ScheduledDate: scheduledDate
            );

            var content = new StringContent(
                JsonSerializer.Serialize(request),
                Encoding.UTF8,
                "application/json");

            var response = await _httpClient.PostAsync("/api/v1/work-orders", content);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.LogError(
                    "Failed to create work order: {StatusCode} - {Error}",
                    response.StatusCode,
                    error);
                throw new Exception($"Failed to create work order: {response.StatusCode}");
            }

            var result = await response.Content.ReadFromJsonAsync<WorkOrderCreatedResponse>();

            if (result == null)
            {
                throw new Exception("Failed to deserialize work order response");
            }

            _logger.LogInformation(
                "Work order {WorkOrderId} created successfully for service request {ServiceRequestId}",
                result.Id,
                serviceRequestId);

            return result.Id;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "HTTP error creating work order for service request {ServiceRequestId}",
                serviceRequestId);
            throw new Exception("WorkOrders Service is unavailable", ex);
        }
    }

    public async Task<WorkOrderDto?> GetWorkOrderByServiceRequestIdAsync(int serviceRequestId)
    {
        try
        {
            _logger.LogInformation(
                "Fetching work order for service request {ServiceRequestId}",
                serviceRequestId);

            var response = await _httpClient.GetAsync(
                $"/api/v1/work-orders/service-request/{serviceRequestId}");

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                _logger.LogInformation(
                    "No work order found for service request {ServiceRequestId}",
                    serviceRequestId);
                return null;
            }

            response.EnsureSuccessStatusCode();
            var workOrder = await response.Content.ReadFromJsonAsync<WorkOrderResponse>();

            if (workOrder == null)
            {
                return null;
            }

            return new WorkOrderDto(
                workOrder.Id,
                workOrder.ServiceRequestId,
                workOrder.TechnicianId,
                workOrder.EquipmentId,
                workOrder.Status,
                workOrder.ScheduledDate
            );
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "Failed to fetch work order for service request {ServiceRequestId}",
                serviceRequestId);
            return null;
        }
    }
}

// Request/Response DTOs for HTTP communication with WorkOrders Service
internal record CreateWorkOrderRequest(
    int ServiceRequestId,
    int TechnicianId,
    int EquipmentId,
    string Description,
    DateTime ScheduledDate
);

internal record WorkOrderCreatedResponse(
    int Id,
    string Status
);

internal record WorkOrderResponse(
    int Id,
    int ServiceRequestId,
    int TechnicianId,
    int EquipmentId,
    string Status,
    DateTime ScheduledDate
);
