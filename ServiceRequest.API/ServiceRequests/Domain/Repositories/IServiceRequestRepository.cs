namespace OsitoPolar.ServiceRequests.Service.Domain.Repositories;

using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects; 
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Repositories; 

public interface IServiceRequestRepository : IBaseRepository<ServiceRequest>
{
    Task<IEnumerable<ServiceRequest>> FindByStatusAsync(EServiceRequestStatus status);
    Task<IEnumerable<ServiceRequest>> FindByEquipmentIdAsync(int equipmentId);
    Task<IEnumerable<ServiceRequest>> FindByAssignedTechnicianIdAsync(int technicianId);
    Task<bool> ExistsByOrderNumberAsync(string orderNumber);
}
