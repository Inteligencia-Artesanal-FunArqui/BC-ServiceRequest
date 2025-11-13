using OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;

namespace OsitoPolar.ServiceRequests.Service.Interfaces.REST.Transform;

public static class AssignTechnicianToServiceRequestCommandFromResourceAssembler
{
    public static AssignTechnicianToServiceRequestCommand ToCommandFromResource(int serviceRequestId, AssignTechnicianToServiceRequestResource resource)
    {
        return new AssignTechnicianToServiceRequestCommand(serviceRequestId, resource.TechnicianId);
    }
}