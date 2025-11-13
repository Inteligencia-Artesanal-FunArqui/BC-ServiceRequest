using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;

namespace OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;

public record UpdateServiceRequestStatusCommand(int ServiceRequestId, EServiceRequestStatus NewStatus);
