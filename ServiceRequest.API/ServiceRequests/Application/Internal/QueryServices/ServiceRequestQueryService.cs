using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Queries;
using OsitoPolar.ServiceRequests.Service.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Domain.Services;

namespace OsitoPolar.ServiceRequests.Service.Application.Internal.QueryServices;


public class ServiceRequestQueryService(IServiceRequestRepository serviceRequestRepository) : IServiceRequestQueryService
{
    public async Task<ServiceRequest?> Handle(GetServiceRequestByIdQuery query)
    {
        return await serviceRequestRepository.FindByIdAsync(query.ServiceRequestId);
    }

    public async Task<IEnumerable<ServiceRequest>> Handle(GetAllServiceRequestsQuery query)
    {
        return await serviceRequestRepository.ListAsync();
    }

    public async Task<IEnumerable<ServiceRequest>> Handle(GetServiceRequestsByStatusQuery query)
    {
        return await serviceRequestRepository.FindByStatusAsync(query.Status);
    }

    public async Task<IEnumerable<ServiceRequest>> Handle(GetServiceRequestsByEquipmentIdQuery query)
    {
        return await serviceRequestRepository.FindByEquipmentIdAsync(query.EquipmentId);
    }
    
}