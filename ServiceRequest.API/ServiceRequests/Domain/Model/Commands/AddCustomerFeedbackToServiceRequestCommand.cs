namespace OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;

public record AddCustomerFeedbackToServiceRequestCommand(
    int ServiceRequestId,
    int Rating
    );