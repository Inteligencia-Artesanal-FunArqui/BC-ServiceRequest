using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Shared.Contracts;

namespace OsitoPolar.ServiceRequests.Service.Interfaces.REST.Transform;

public static class ServiceRequestResourceFromEntityAssembler
{
    public static ServiceRequestResource ToResourceFromEntity(ServiceRequest entity)
    {
        return new ServiceRequestResource(
            entity.Id,
            entity.OrderNumber,
            entity.Title,
            entity.Description,
            entity.IssueDetails,
            entity.ClientId,
            entity.CompanyId,
            entity.EquipmentId,
            entity.RequestTime,
            SnakeCase.Of(entity.Status),
            SnakeCase.Of(entity.Priority),
            SnakeCase.Of(entity.Urgency),
            entity.IsEmergency,
            entity.ServiceType.ToString(),
            //entity.ReportedByUser != null ? UserResourceFromEntityAssembler.ToResourceFromEntity(entity.ReportedByUser) : null,
            //EquipmentResourceFromEntityAssembler.ToResourceFromEntity(entity.Equipment),
            //entity.AssignedTechnician != null ? TechnicianResourceFromEntityAssembler.ToResourceFromEntity(entity.AssignedTechnician) : null,
            entity.ScheduledDate,
            entity.TimeSlot,
            entity.ServiceAddress,
            entity.DesiredCompletionDate,
            entity.ActualCompletionDate,
            //entity.ResolutionDetails,
            //entity.TechnicianNotes,
            //entity.Cost,
            entity.CustomerFeedbackRating,
            entity.AssignedTechnicianId
        );
    }
}