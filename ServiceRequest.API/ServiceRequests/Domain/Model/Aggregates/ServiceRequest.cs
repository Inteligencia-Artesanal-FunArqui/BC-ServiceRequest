using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Exceptions;

namespace OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;

/// <summary>
/// Represents a service request for a refrigeration equipment.
/// </summary>
public partial class ServiceRequest
{
    public int Id { get; private set; }
    public string OrderNumber { get; private set; }
    public string Title { get; private set; }
    public string Description { get; private set; }
    public string IssueDetails { get; private set; }
    public DateTimeOffset RequestTime { get; private set; }
    public EServiceRequestStatus Status { get; private set; }
    public EPriority Priority { get; private set; }
    public EUrgency Urgency { get; private set; }
    public bool IsEmergency { get; private set; }
    public EServiceType ServiceType { get; private set; }

    public int ClientId { get; private set; } 
    public int CompanyId { get; private set; }
    public int EquipmentId { get; private set; }
    public int? AssignedTechnicianId { get; private set; }
    public DateTimeOffset? ScheduledDate { get; private set; }
    public string TimeSlot { get; private set; }
    public string ServiceAddress { get; private set; }

    public DateTimeOffset? DesiredCompletionDate { get; private set; }
    public DateTimeOffset? ActualCompletionDate { get; private set; }
    public string ResolutionDetails { get; private set; }
    public string TechnicianNotes { get; private set; }
    public decimal? Cost { get; private set; }
    public int? CustomerFeedbackRating { get; private set; }
    public DateTimeOffset? FeedbackSubmissionDate { get; private set; }

    /// <summary>Optimistic concurrency token, bumped on every state change.</summary>
    public int Version { get; private set; }

    private static readonly IReadOnlyDictionary<EServiceRequestStatus, EServiceRequestStatus[]> Transitions =
        new Dictionary<EServiceRequestStatus, EServiceRequestStatus[]>
        {
            [EServiceRequestStatus.Pending] = new[] { EServiceRequestStatus.Accepted, EServiceRequestStatus.Rejected, EServiceRequestStatus.Cancelled },
            [EServiceRequestStatus.Accepted] = new[] { EServiceRequestStatus.InProgress, EServiceRequestStatus.Resolved, EServiceRequestStatus.Cancelled },
            [EServiceRequestStatus.InProgress] = new[] { EServiceRequestStatus.Resolved, EServiceRequestStatus.Cancelled },
            [EServiceRequestStatus.Resolved] = Array.Empty<EServiceRequestStatus>(),
            [EServiceRequestStatus.Cancelled] = Array.Empty<EServiceRequestStatus>(),
            [EServiceRequestStatus.Rejected] = Array.Empty<EServiceRequestStatus>(),
        };

    public static bool CanTransition(EServiceRequestStatus from, EServiceRequestStatus to) =>
        from == to || (Transitions.TryGetValue(from, out var next) && next.Contains(to));

    private void Move(EServiceRequestStatus to)
    {
        if (to == Status) return;
        if (!CanTransition(Status, to))
            throw new InvalidStatusTransitionException("ServiceRequest", Status.ToString(), to.ToString());
        Status = to;
        Version++;
    }
    
    protected ServiceRequest()
    {
        OrderNumber = Guid.NewGuid().ToString();
        Title = string.Empty;
        Description = string.Empty;
        IssueDetails = string.Empty;
        RequestTime = DateTimeOffset.UtcNow;
        Status = EServiceRequestStatus.Pending;
        Priority = EPriority.Medium;
        Urgency = EUrgency.Normal;
        IsEmergency = false;
        ServiceType = EServiceType.Diagnostic;
        TimeSlot = string.Empty;
        ServiceAddress = string.Empty;
        ResolutionDetails = string.Empty;
        TechnicianNotes = string.Empty;
    }

    public ServiceRequest(
        string title,
        string description,
        string issueDetails,
        int clientId,
        int companyId,
        int equipmentId,
        EServiceType serviceType,
        EPriority priority = EPriority.Medium,
        EUrgency urgency = EUrgency.Normal,
        bool isEmergency = false,
        DateTimeOffset? scheduledDate = null,
        string timeSlot = "",
        string serviceAddress = "") : this()
    {
        Title = title;
        Description = description;
        IssueDetails = issueDetails;
        ClientId = clientId;
        CompanyId = companyId;
        EquipmentId = equipmentId;
        ServiceType = serviceType;
        Priority = priority;
        Urgency = urgency;
        IsEmergency = isEmergency;
        ScheduledDate = scheduledDate;
        TimeSlot = timeSlot;
        ServiceAddress = serviceAddress;
    }

    public void AssignTechnician(int technicianId)
    {
        if (technicianId <= 0)
            throw new ArgumentException("Technician ID must be positive.", nameof(technicianId));
        if (Status != EServiceRequestStatus.Pending && Status != EServiceRequestStatus.Accepted)
            throw new InvalidOperationException("Only pending or accepted service requests can be assigned a technician.");
        if (AssignedTechnicianId == technicianId && Status == EServiceRequestStatus.Accepted) return; // idempotent

        AssignedTechnicianId = technicianId;
        Move(EServiceRequestStatus.Accepted);
        Version++;
    }

    public void UpdateStatus(EServiceRequestStatus newStatus)
    {
        if (newStatus == Status) return; // repeating the same status is a no-op
        Move(newStatus);
        if (newStatus == EServiceRequestStatus.Resolved)
            ActualCompletionDate = DateTimeOffset.UtcNow;
    }

    public void Reject()
    {
        if (Status == EServiceRequestStatus.Rejected) return;
        Move(EServiceRequestStatus.Rejected);
    }

    public void Cancel()
    {
        if (Status == EServiceRequestStatus.Cancelled) return;
        Move(EServiceRequestStatus.Cancelled);
    }

    public void AddResolutionDetails(string resolution, string technicianNotes, decimal? cost)
    {
        Move(EServiceRequestStatus.Resolved);
        ResolutionDetails = resolution;
        TechnicianNotes = technicianNotes;
        Cost = cost;
        ActualCompletionDate ??= DateTimeOffset.UtcNow;
    }
    
    public void AddCustomerFeedback(int rating)
    {
        if (rating < 1 || rating > 5)
            throw new ArgumentOutOfRangeException(nameof(rating), "Rating must be between 1 and 5.");
        if (Status != EServiceRequestStatus.Resolved)
            throw new InvalidOperationException("Cannot add feedback to an unresolved service request.");

        CustomerFeedbackRating = rating;
        FeedbackSubmissionDate = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Provider accepts the service request from the marketplace (Uber-style)
    /// Only pending requests can be accepted, and only if not already assigned
    /// </summary>
    /// <returns>true when this call changed the request; false for an idempotent repeat by the same provider.</returns>
    public bool AcceptByProvider(int providerId)
    {
        if (providerId <= 0)
            throw new ArgumentException("Provider ID must be positive.", nameof(providerId));

        if (Status == EServiceRequestStatus.Accepted && CompanyId == providerId)
            return false; // same provider repeating the accept

        if (Status != EServiceRequestStatus.Pending)
            throw new InvalidOperationException("Only pending service requests can be accepted.");

        if (CompanyId != 0 && CompanyId != providerId)
            throw new InvalidOperationException("This service request is already assigned to another provider.");

        CompanyId = providerId;
        Move(EServiceRequestStatus.Accepted);
        return true;
    }
}
