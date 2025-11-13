using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;

namespace OsitoPolar.ServiceRequests.Service.Domain.Services;


public interface IServiceRequestCommandService
{
    Task<ServiceRequest?> Handle(CreateServiceRequestCommand command);
    Task<ServiceRequest?> Handle(UpdateServiceRequestCommand command);
    Task<ServiceRequest?> Handle(AssignTechnicianToServiceRequestCommand command);
    Task<ServiceRequest?> Handle(AddCustomerFeedbackToServiceRequestCommand command);
    Task<ServiceRequest?> Handle(RejectServiceRequestCommand command);
    Task<ServiceRequest?> Handle(CancelServiceRequestCommand command);
    Task<ServiceRequest?> Handle(AcceptServiceRequestCommand command);
}