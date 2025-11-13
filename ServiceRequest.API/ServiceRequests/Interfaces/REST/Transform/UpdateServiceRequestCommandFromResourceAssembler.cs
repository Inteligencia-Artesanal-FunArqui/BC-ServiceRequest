using OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;
using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;

namespace OsitoPolar.ServiceRequests.Service.Interfaces.REST.Transform;


public static class UpdateServiceRequestCommandFromResourceAssembler
{
    public static UpdateServiceRequestCommand ToCommandFromResource(int id, UpdateServiceRequestResource resource)
    {
        Enum.TryParse(resource.Status, true, out EServiceRequestStatus status);
        Enum.TryParse(resource.Priority, true, out EPriority priority);
        Enum.TryParse(resource.Urgency, true, out EUrgency urgency);
        Enum.TryParse(resource.ServiceType, true, out EServiceType serviceType);

        return new UpdateServiceRequestCommand(
            id,
            resource.Title,
            resource.Description,
            resource.IssueDetails,
            status,
            priority,
            urgency,
            resource.IsEmergency,
            serviceType, 
            resource.AssignedTechnicianId,
            resource.ScheduledDate,
            resource.TimeSlot,
            resource.ServiceAddress
        );
    }
}
