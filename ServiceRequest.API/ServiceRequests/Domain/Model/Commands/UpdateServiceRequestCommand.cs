namespace OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;

using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;

public record UpdateServiceRequestCommand(
    int Id,
    string Title,
    string Description,
    string IssueDetails,
    EServiceRequestStatus Status,
    EPriority Priority,
    EUrgency Urgency,
    bool IsEmergency,
    EServiceType ServiceType, 
    int? AssignedTechnicianId,
    DateTimeOffset? ScheduledDate,
    string TimeSlot,
    string ServiceAddress
);
