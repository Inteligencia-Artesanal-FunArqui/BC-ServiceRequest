using MassTransit;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.ServiceRequests.Service.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Exceptions;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Inbox;

namespace OsitoPolar.ServiceRequests.Service.Application.EventHandlers;

/// <summary>
/// Consumes WorkOrderCompletedEvent from WorkOrders Service via RabbitMQ.
/// Updates the ServiceRequest status to Resolved when the associated WorkOrder is completed.
/// </summary>
public class WorkOrderCompletedEventConsumer : IConsumer<WorkOrderCompletedEvent>
{
    private readonly IServiceRequestRepository _serviceRequestRepository;
    private readonly IInbox _inbox;
    private readonly ILogger<WorkOrderCompletedEventConsumer> _logger;

    public WorkOrderCompletedEventConsumer(
        IServiceRequestRepository serviceRequestRepository,
        IInbox inbox,
        ILogger<WorkOrderCompletedEventConsumer> logger)
    {
        _serviceRequestRepository = serviceRequestRepository;
        _inbox = inbox;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<WorkOrderCompletedEvent> context)
    {
        var eventData = context.Message;

        _logger.LogInformation(
            "[ServiceRequests] WorkOrderCompletedEvent received - WorkOrderId={WorkOrderId}, ServiceRequestId={ServiceRequestId}, Status={Status}",
            eventData.WorkOrderId, eventData.ServiceRequestId, eventData.FinalStatus);

        try
        {
            var processed = await _inbox.RunOnceAsync("WorkOrderCompleted", $"wo:{eventData.WorkOrderId}", async () =>
            {
                var serviceRequest = await _serviceRequestRepository.FindByIdAsync(eventData.ServiceRequestId);
                if (serviceRequest == null)
                {
                    _logger.LogWarning(
                        "[ServiceRequests] ServiceRequest {ServiceRequestId} not found for WorkOrder {WorkOrderId}",
                        eventData.ServiceRequestId, eventData.WorkOrderId);
                    return;
                }

                // Resolved is the terminal state shared with Subscriptions (payment gate)
                if (eventData.FinalStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
                    eventData.FinalStatus.Equals("CompletedWithIssues", StringComparison.OrdinalIgnoreCase) ||
                    eventData.FinalStatus.Equals("Resolved", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        serviceRequest.UpdateStatus(EServiceRequestStatus.Resolved);
                        _serviceRequestRepository.Update(serviceRequest);
                    }
                    catch (InvalidStatusTransitionException ex)
                    {
                        // e.g. request was cancelled meanwhile: nothing to retry
                        _logger.LogWarning("[ServiceRequests] Ignoring completion for SR {Id}: {Message}", serviceRequest.Id, ex.Message);
                    }
                }
            });

            if (!processed)
                _logger.LogInformation("[ServiceRequests] Duplicate WorkOrderCompleted for WO {WorkOrderId} ignored", eventData.WorkOrderId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[ServiceRequests] Error processing WorkOrderCompletedEvent for WorkOrderId={WorkOrderId}",
                eventData.WorkOrderId);
            throw;
        }
    }
}
