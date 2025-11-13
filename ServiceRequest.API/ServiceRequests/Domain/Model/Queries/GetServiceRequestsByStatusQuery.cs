using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;

namespace OsitoPolar.ServiceRequests.Service.Domain.Model.Queries;

public record GetServiceRequestsByStatusQuery(EServiceRequestStatus Status);
