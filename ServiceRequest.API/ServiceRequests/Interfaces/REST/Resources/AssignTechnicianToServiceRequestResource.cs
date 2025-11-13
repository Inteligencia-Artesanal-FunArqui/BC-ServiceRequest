using System.ComponentModel.DataAnnotations;

namespace OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;

public class AssignTechnicianToServiceRequestResource
{
    [Required]
    public int TechnicianId { get; set; }
}