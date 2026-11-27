using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Domain.Services;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Events;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Services;
using OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http;
using MassTransit;
using OsitoPolar.Shared.Events.Events;

namespace OsitoPolar.ServiceRequests.Service.Application.Internal.CommandServices;

public class ServiceRequestCommandService : IServiceRequestCommandService
{
    private readonly IServiceRequestRepository serviceRequestRepository;
    private readonly IUnitOfWork unitOfWork;
    private readonly INotificationsHttpFacade notificationsFacade;
    private readonly IProfilesHttpFacade profilesFacade;
    private readonly IEquipmentHttpFacade equipmentFacade;
    private readonly IPublishEndpoint publishEndpoint;

    public ServiceRequestCommandService(
        IServiceRequestRepository serviceRequestRepository,
        IUnitOfWork unitOfWork,
        INotificationsHttpFacade notificationsFacade,
        IProfilesHttpFacade profilesFacade,
        IEquipmentHttpFacade equipmentFacade,
        IPublishEndpoint publishEndpoint)
    {
        this.serviceRequestRepository = serviceRequestRepository;
        this.unitOfWork = unitOfWork;
        this.notificationsFacade = notificationsFacade;
        this.profilesFacade = profilesFacade;
        this.equipmentFacade = equipmentFacade;
        this.publishEndpoint = publishEndpoint;
    }
    public async Task<ServiceRequest?> Handle(CreateServiceRequestCommand command)
    {
        var serviceRequest = new ServiceRequest(
            command.Title,
            command.Description,
            command.IssueDetails,
            command.ClientId, 
            command.CompanyId,
            command.EquipmentId,
            command.ServiceType,
            command.Priority,
            command.Urgency,
            command.IsEmergency,
            command.ScheduledDate,
            command.TimeSlot,
            command.ServiceAddress
        );

        await serviceRequestRepository.AddAsync(serviceRequest);
        await unitOfWork.CompleteAsync();

        return serviceRequest;
    }
    
    
    public async Task<ServiceRequest?> Handle(UpdateServiceRequestCommand command)
    {
        var serviceRequest = await serviceRequestRepository.FindByIdAsync(command.Id);
        if (serviceRequest is null) return null; 

        if (command.AssignedTechnicianId.HasValue)
        {
            serviceRequest.AssignTechnician(command.AssignedTechnicianId.Value);
        }
        serviceRequest.UpdateStatus(command.Status);
        
        // serviceRequest.UpdateTitle(command.Title);
        // serviceRequest.UpdateDescription(command.Description);
        // serviceRequest.UpdateIssueDetails(command.IssueDetails);
        // serviceRequest.UpdatePriority(command.Priority);
        // serviceRequest.UpdateUrgency(command.Urgency);
        // serviceRequest.UpdateIsEmergency(command.IsEmergency);
        // serviceRequest.UpdateServiceType(command.ServiceType);
        // serviceRequest.UpdateScheduledDate(command.ScheduledDate);
        // serviceRequest.UpdateTimeSlot(command.TimeSlot);
        // serviceRequest.UpdateServiceAddress(command.ServiceAddress);


        await unitOfWork.CompleteAsync();
        return serviceRequest;
    }

    public async Task<ServiceRequest?> Handle(AssignTechnicianToServiceRequestCommand command)
    {
        var serviceRequest = await serviceRequestRepository.FindByIdAsync(command.ServiceRequestId);
        if (serviceRequest == null) return null;

        serviceRequest.AssignTechnician(command.TechnicianId);
        serviceRequestRepository.Update(serviceRequest);
        await unitOfWork.CompleteAsync();

        // Publish TechnicianAssignedToServiceRequestEvent
        try
        {
            var technicianAssignedEvent = new OsitoPolar.Shared.Events.Events.TechnicianAssignedToServiceRequestEvent
            {
                ServiceRequestId = serviceRequest.Id,
                TechnicianId = command.TechnicianId,
                EquipmentId = serviceRequest.EquipmentId,
                Title = serviceRequest.Title,
                Description = serviceRequest.Description,
                IssueDetails = serviceRequest.IssueDetails,
                ServiceType = serviceRequest.ServiceType.ToString(),
                Priority = serviceRequest.Priority.ToString(),
                ScheduledDate = serviceRequest.ScheduledDate?.DateTime,
                TimeSlot = serviceRequest.TimeSlot,
                ServiceAddress = serviceRequest.ServiceAddress,
                AssignedAt = DateTime.UtcNow
            };

            await publishEndpoint.Publish(technicianAssignedEvent);
            Console.WriteLine($"[ServiceRequest] Published TechnicianAssignedEvent for SR {serviceRequest.Id}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ServiceRequest] WARNING: Failed to publish TechnicianAssignedEvent: {ex.Message}");
        }

        return serviceRequest;
    }

    public async Task<ServiceRequest?> Handle(AddCustomerFeedbackToServiceRequestCommand command)
    {
        var serviceRequest = await serviceRequestRepository.FindByIdAsync(command.ServiceRequestId);
        if (serviceRequest == null) return null;

        serviceRequest.AddCustomerFeedback(command.Rating);
        serviceRequestRepository.Update(serviceRequest);
        await unitOfWork.CompleteAsync();

        // NOTE: Feedback update for WorkOrder is now handled by WorkOrder BC directly
        // No cross-BC coupling needed here

        return serviceRequest;
    }

    public async Task<ServiceRequest?> Handle(RejectServiceRequestCommand command)
    {
        var serviceRequest = await serviceRequestRepository.FindByIdAsync(command.ServiceRequestId);
        if (serviceRequest == null) return null;

        serviceRequest.Reject();
        serviceRequestRepository.Update(serviceRequest); 
        await unitOfWork.CompleteAsync();

        return serviceRequest;
    }

    public async Task<ServiceRequest?> Handle(CancelServiceRequestCommand command)
    {
        var serviceRequest = await serviceRequestRepository.FindByIdAsync(command.ServiceRequestId);
        if (serviceRequest == null) return null;

        serviceRequest.Cancel();
        serviceRequestRepository.Update(serviceRequest);
        await unitOfWork.CompleteAsync();

        return serviceRequest;
    }

    /// <summary>
    /// Provider accepts a service request from the marketplace (Uber-style)
    /// </summary>
    public async Task<ServiceRequest?> Handle(AcceptServiceRequestCommand command)
    {
        var serviceRequest = await serviceRequestRepository.FindByIdAsync(command.ServiceRequestId);
        if (serviceRequest == null)
            return null;

        try
        {
            // Idempotent for the same provider; a concurrent winner makes the save conflict (-> null / 409).
            var changed = serviceRequest.AcceptByProvider(command.ProviderId);
            if (!changed) return serviceRequest;

            serviceRequestRepository.Update(serviceRequest);
            await unitOfWork.CompleteAsync();

            // Publish ServiceRequestAcceptedEvent
            try
            {
                var serviceRequestAcceptedEvent = new ServiceRequestAcceptedEvent
                {
                    ServiceRequestId = serviceRequest.Id,
                    ProviderId = command.ProviderId,
                    ClientId = serviceRequest.ClientId,
                    EquipmentId = serviceRequest.EquipmentId,
                    Title = serviceRequest.Title,
                    Description = serviceRequest.Description,
                    IssueDetails = serviceRequest.IssueDetails,
                    ServiceType = serviceRequest.ServiceType.ToString(),
                    Priority = serviceRequest.Priority.ToString(),
                    ScheduledDate = serviceRequest.ScheduledDate?.DateTime,
                    TimeSlot = serviceRequest.TimeSlot,
                    ServiceAddress = serviceRequest.ServiceAddress,
                    AcceptedAt = DateTime.UtcNow
                };

                await publishEndpoint.Publish(serviceRequestAcceptedEvent);
                Console.WriteLine($"[ServiceRequest] Published ServiceRequestAcceptedEvent for SR {serviceRequest.Id}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ServiceRequest] WARNING: Failed to publish ServiceRequestAcceptedEvent: {ex.Message}");
            }

            // Generate notification for owner
            try
            {
                var providerCompanyName = await profilesFacade.FetchProviderCompanyNameAsync(command.ProviderId);
                var equipmentExists = await equipmentFacade.EquipmentExistsAsync(serviceRequest.EquipmentId);

                if (!string.IsNullOrEmpty(providerCompanyName) && equipmentExists)
                {
                    // Create in-app notification
                    var message = $"{providerCompanyName} has accepted your service request: {serviceRequest.Title}";
                    await notificationsFacade.CreateInAppNotificationAsync(
                        serviceRequest.ClientId,
                        "✅ Service Request Accepted",
                        message,
                        type: "service_update",
                        severity: "success"
                    );
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ServiceRequest] Error generating notification: {ex.Message}");
                // Don't fail the request if notification fails
            }

            return serviceRequest;
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            // Service request already accepted by another provider (or lost the race)
            return null;
        }
    }
}