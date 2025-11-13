namespace OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;

public record AssignTechnicianToServiceRequestCommand(int ServiceRequestId, int TechnicianId);
