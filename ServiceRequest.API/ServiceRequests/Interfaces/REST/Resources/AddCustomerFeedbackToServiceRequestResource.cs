using System.ComponentModel.DataAnnotations;

namespace OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;

public class AddCustomerFeedbackToServiceRequestResource
{
    [Required]
    [Range(1, 5)] 
    public int Rating { get; set; }
}