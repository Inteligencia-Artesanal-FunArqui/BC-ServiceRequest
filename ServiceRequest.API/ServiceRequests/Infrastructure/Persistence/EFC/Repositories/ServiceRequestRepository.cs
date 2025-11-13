using Microsoft.EntityFrameworkCore;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;
using OsitoPolar.ServiceRequests.Service.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Persistence.EFC.Repositories;

namespace OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Repositories;


public class ServiceRequestRepository(ServiceRequestsDbContext context) : BaseRepository<ServiceRequest>(context), IServiceRequestRepository
{
    public async Task<IEnumerable<ServiceRequest>> FindByStatusAsync(EServiceRequestStatus status)
    {
        return await Context.Set<ServiceRequest>()
            //.Include(sr => sr.Equipment)
            //.Include(sr => sr.ReportedByUser)
            //.Include(sr => sr.AssignedTechnician)
            .Where(sr => sr.Status == status)
            .ToListAsync();
    }

    public async Task<IEnumerable<ServiceRequest>> FindByEquipmentIdAsync(int equipmentId)
    {
        return await Context.Set<ServiceRequest>()
            //.Include(sr => sr.Equipment)
            //.Include(sr => sr.ReportedByUser)
            //.Include(sr => sr.AssignedTechnician)
            .Where(sr => sr.EquipmentId == equipmentId)
            .ToListAsync();
    }

    public async Task<IEnumerable<ServiceRequest>> FindByAssignedTechnicianIdAsync(int technicianId)
    {
        return await Context.Set<ServiceRequest>()
            //.Include(sr => sr.Equipment)
            //.Include(sr => sr.ReportedByUser)
            //.Include(sr => sr.AssignedTechnician)
            .Where(sr => sr.AssignedTechnicianId == technicianId)
            .ToListAsync();
    }

    public async Task<bool> ExistsByOrderNumberAsync(string orderNumber)
    {
        return await Context.Set<ServiceRequest>()
            .AnyAsync(sr => sr.OrderNumber == orderNumber);
    }

    public new async Task<ServiceRequest?> FindByIdAsync(int id)
    {
        return await Context.Set<ServiceRequest>()
            //.Include(sr => sr.Equipment)
            //.Include(sr => sr.ReportedByUser)
            //.Include(sr => sr.AssignedTechnician)
            .FirstOrDefaultAsync(sr => sr.Id == id);
    }

    public new async Task<IEnumerable<ServiceRequest>> ListAsync()
    {
        return await Context.Set<ServiceRequest>()
            //.Include(sr => sr.Equipment)
            //.Include(sr => sr.ReportedByUser)
            //.Include(sr => sr.AssignedTechnician)
            .ToListAsync();
    }
}
