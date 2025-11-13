using OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;

namespace OsitoPolar.ServiceRequests.Service.Interfaces.REST.Transform;

public static class AddCustomerFeedbackToServiceRequestCommandFromResourceAssembler
{
    public static AddCustomerFeedbackToServiceRequestCommand ToCommandFromResource(int serviceRequestId, AddCustomerFeedbackToServiceRequestResource resource)
    {
        return new AddCustomerFeedbackToServiceRequestCommand(serviceRequestId, resource.Rating);
    }
}