using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Queries;

namespace OsitoPolar.ServiceRequests.Service.Domain.Services;

public interface IServiceRequestQueryService
{
    Task<ServiceRequest?> Handle(GetServiceRequestByIdQuery query);
    Task<IEnumerable<ServiceRequest>> Handle(GetAllServiceRequestsQuery query);
    Task<IEnumerable<ServiceRequest>> Handle(GetServiceRequestsByStatusQuery query);
    Task<IEnumerable<ServiceRequest>> Handle(GetServiceRequestsByEquipmentIdQuery query);
}
