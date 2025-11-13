using OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;
using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;

namespace OsitoPolar.ServiceRequests.Service.Interfaces.REST.Transform;

public static class CreateServiceRequestCommandFromResourceAssembler
{
    public static CreateServiceRequestCommand ToCommandFromResource(CreateServiceRequestResource resource)
    {
        Enum.TryParse(resource.Priority, true, out EPriority priority);
        Enum.TryParse(resource.Urgency, true, out EUrgency urgency);
        Enum.TryParse(resource.ServiceType, true, out EServiceType serviceType); 
        return new CreateServiceRequestCommand(
            resource.Title,
            resource.Description,
            resource.IssueDetails,
            resource.ClientId, 
            resource.CompanyId,
            resource.EquipmentId,
            serviceType, 
            resource.ReportedByUserId,
            priority,
            urgency,
            resource.IsEmergency,
            resource.ScheduledDate,
            resource.TimeSlot,
            resource.ServiceAddress
        );
    }
}