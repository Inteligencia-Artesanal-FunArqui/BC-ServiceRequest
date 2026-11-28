using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Aggregates;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Queries;
using OsitoPolar.ServiceRequests.Service.Shared.Contracts;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Tokens.JWT.Services;
using OsitoPolar.ServiceRequests.Service.Domain.Model.ValueObjects;
using OsitoPolar.ServiceRequests.Service.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Domain.Services;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Transform;
using Swashbuckle.AspNetCore.Annotations;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;
using OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Pipeline.Middleware;

namespace OsitoPolar.ServiceRequests.Service.Interfaces.REST;

/// <summary>
/// REST API controller for managing Service Requests.
/// Phase 2: Using HTTP Facades to communicate with other microservices
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Available Service Request Endpoints")]
public class ServiceRequestsController : ControllerBase
{
    private readonly IServiceRequestCommandService _serviceRequestCommandService;
    private readonly IServiceRequestQueryService _serviceRequestQueryService;
    private readonly IServiceRequestRepository _serviceRequestRepository;
    private readonly IProfilesContextFacade _profilesFacade;
    private readonly IEquipmentContextFacade _equipmentFacade;
    private readonly ILogger<ServiceRequestsController> _logger;

    public ServiceRequestsController(
        IServiceRequestCommandService serviceRequestCommandService,
        IServiceRequestQueryService serviceRequestQueryService,
        IServiceRequestRepository serviceRequestRepository,
        IProfilesContextFacade profilesFacade,
        IEquipmentContextFacade equipmentFacade,
        ILogger<ServiceRequestsController> logger)
    {
        _serviceRequestCommandService = serviceRequestCommandService;
        _serviceRequestQueryService = serviceRequestQueryService;
        _serviceRequestRepository = serviceRequestRepository;
        _profilesFacade = profilesFacade;
        _equipmentFacade = equipmentFacade;
        _logger = logger;
    }

    /// <summary>
    /// Creates a new service request in the system.
    /// For Phase 2, authentication is simplified - pass userId in request body
    /// </summary>
    [HttpPost]
    [SwaggerOperation(
        Summary = "Create Service Request",
        Description = "Creates a new service request in the system",
        OperationId = "CreateServiceRequest")]
    [SwaggerResponse(StatusCodes.Status201Created, "Service Request created", typeof(ServiceRequestResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "The service request could not be created")]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "Equipment does not belong to the owner")]
    public async Task<IActionResult> CreateServiceRequest([FromBody] CreateServiceRequestResource resource)
    {
        try
        {
            // Identity comes from the token; a body id is only honoured for admin/service callers
            var denied = HttpContext.EnsureSelfOrPrivileged(resource.ReportedByUserId);
            if (denied != null) return denied;

            var caller = HttpContext.GetCaller()!;
            var userId = caller.IsPrivileged() && resource.ReportedByUserId > 0
                ? resource.ReportedByUserId.Value
                : caller.Id;
            if (userId <= 0)
                return BadRequest(new { message = "ReportedByUserId is required" });

            // Verify user is an owner
            var isOwner = await _profilesFacade.IsUserAnOwner(userId);
            if (!isOwner)
            {
                _logger.LogWarning("User {UserId} is not an owner", userId);
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "User is not an owner. Only owners can create service requests." });
            }

            var ownerId = await _profilesFacade.FetchOwnerIdByUserId(userId);
            if (ownerId == 0)
            {
                _logger.LogWarning("Owner profile not found for user {UserId}", userId);
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Owner profile not found." });
            }

            // Verify equipment exists and ownership
            var equipmentExists = await _equipmentFacade.EquipmentExists(resource.EquipmentId);
            if (!equipmentExists)
            {
                _logger.LogWarning("Equipment {EquipmentId} not found", resource.EquipmentId);
                return NotFound(new { message = "Equipment not found" });
            }

            var isOwned = await _equipmentFacade.IsEquipmentOwnedBy(resource.EquipmentId, ownerId);
            if (!isOwned)
            {
                _logger.LogWarning(
                    "Equipment {EquipmentId} is not owned by owner {OwnerId}",
                    resource.EquipmentId,
                    ownerId);
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "You can only create service requests for your own equipment" });
            }

            // The requester is the caller's owner profile, never a client-supplied id
            var clientId = caller.IsPrivileged() && resource.ClientId > 0 ? resource.ClientId : ownerId;
            var createServiceRequestCommand = CreateServiceRequestCommandFromResourceAssembler.ToCommandFromResource(resource with { ClientId = clientId });
            var serviceRequest = await _serviceRequestCommandService.Handle(createServiceRequestCommand);

            if (serviceRequest is null)
            {
                return BadRequest(new { message = "The service request could not be created" });
            }

            var createdResource = ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(serviceRequest);
            return CreatedAtAction(nameof(GetServiceRequestById), new { serviceRequestId = createdResource.Id }, createdResource);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating service request");
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Lists the caller's service requests. Owners see their own, providers see assigned + marketplace
    /// (pending), admin/service see all. Filters: status (snake_case), equipmentId; paging via page/pageSize.
    /// </summary>
    [HttpGet]
    [SwaggerOperation(
        Summary = "Get Service Requests (caller scoped)",
        Description = "Returns the service requests visible to the caller, with X-Total-Count",
        OperationId = "GetAllServiceRequests")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of service requests", typeof(IEnumerable<ServiceRequestResource>))]
    public async Task<IActionResult> GetAllServiceRequests(
        [FromQuery] string? status, [FromQuery] int? equipmentId, [FromQuery] int? page, [FromQuery] int? pageSize)
    {
        var caller = HttpContext.GetCaller();
        if (caller == null) return Unauthorized(new ProblemDetails { Status = 401, Title = "Unauthorized" });

        var all = await _serviceRequestQueryService.Handle(new GetAllServiceRequestsQuery());
        IEnumerable<ServiceRequest> visible;
        if (caller.IsPrivileged()) visible = all;
        else if (caller.Role.Equals(Roles.Owner, StringComparison.OrdinalIgnoreCase))
        {
            var ownerId = await _profilesFacade.FetchOwnerIdByUserId(caller.Id);
            visible = ownerId == 0 ? Enumerable.Empty<ServiceRequest>() : all.Where(r => r.ClientId == ownerId);
        }
        else if (caller.Role.Equals(Roles.Provider, StringComparison.OrdinalIgnoreCase))
        {
            var providerId = await _profilesFacade.FetchRenterProviderIdByUserId(caller.Id);
            visible = providerId == 0
                ? Enumerable.Empty<ServiceRequest>()
                : all.Where(r => r.CompanyId == providerId || r.Status == EServiceRequestStatus.Pending);
        }
        else visible = Enumerable.Empty<ServiceRequest>();

        if (!string.IsNullOrWhiteSpace(status))
        {
            var key = SnakeCase.Key(status);
            visible = visible.Where(r => SnakeCase.Key(r.Status.ToString()) == key);
        }
        if (equipmentId.HasValue) visible = visible.Where(r => r.EquipmentId == equipmentId.Value);

        var resources = visible.OrderByDescending(r => r.RequestTime)
            .Select(ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity).ToList();
        return this.PagedOk(resources, page, pageSize);
    }

    /// <summary>
    /// Gets a service request by its unique identifier.
    /// </summary>
    [HttpGet("{serviceRequestId:int}")]
    [SwaggerOperation(
        Summary = "Get Service Request by Id",
        Description = "Returns a service request by its unique identifier",
        OperationId = "GetServiceRequestById")]
    [SwaggerResponse(StatusCodes.Status200OK, "Service Request found", typeof(ServiceRequestResource))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Service Request not found")]
    public async Task<IActionResult> GetServiceRequestById(int serviceRequestId)
    {
        try
        {
            var getServiceRequestByIdQuery = new GetServiceRequestByIdQuery(serviceRequestId);
            var serviceRequest = await _serviceRequestQueryService.Handle(getServiceRequestByIdQuery);

            if (serviceRequest is null)
            {
                return NotFound(new { message = "Service request not found" });
            }

            // Participants only (requesting owner, assigned provider, privileged); providers may also see pending ones (marketplace).
            var denied = await DenyUnlessParticipant(serviceRequest, pendingVisibleToProviders: true);
            if (denied != null) return denied;

            var resource = ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(serviceRequest);
            return Ok(resource);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching service request {ServiceRequestId}", serviceRequestId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Gets all service requests for a specific equipment.
    /// </summary>
    [HttpGet("equipment/{equipmentId:int}")]
    [SwaggerOperation(
        Summary = "Get Service Requests by Equipment",
        Description = "Returns all service requests for a specific equipment",
        OperationId = "GetServiceRequestsByEquipment")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of service requests", typeof(IEnumerable<ServiceRequestResource>))]
    public async Task<IActionResult> GetServiceRequestsByEquipment(int equipmentId)
    {
        try
        {
            var query = new GetServiceRequestsByEquipmentIdQuery(equipmentId);
            var serviceRequests = await _serviceRequestQueryService.Handle(query);

            var visible = new List<ServiceRequest>();
            foreach (var sr in serviceRequests)
                if (await DenyUnlessParticipant(sr, pendingVisibleToProviders: true) == null) visible.Add(sr);

            var resources = visible.Select(ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity).ToList();
            return Ok(resources);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching service requests for equipment {EquipmentId}", equipmentId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Updates an existing service request in the system.
    /// </summary>
    [HttpPut("{serviceRequestId:int}")]
    [SwaggerOperation(
        Summary = "Update an existing Service Request",
        Description = "Updates an existing service request in the system",
        OperationId = "UpdateServiceRequest")]
    [SwaggerResponse(StatusCodes.Status200OK, "Service Request updated", typeof(ServiceRequestResource))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Service Request not found")]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Failed to update service request")]
    public async Task<IActionResult> UpdateServiceRequest([FromRoute] int serviceRequestId, [FromBody] UpdateServiceRequestResource resource)
    {
        var accessError = await DenyUnlessWriter(serviceRequestId);
        if (accessError != null) return accessError;
        try
        {
            var updateServiceRequestCommand = UpdateServiceRequestCommandFromResourceAssembler.ToCommandFromResource(serviceRequestId, resource);
            var updatedServiceRequest = await _serviceRequestCommandService.Handle(updateServiceRequestCommand);

            if (updatedServiceRequest is null)
            {
                return NotFound(new { message = "Service Request not found or could not be updated" });
            }

            var updatedResource = ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(updatedServiceRequest);
            return Ok(updatedResource);
        }
        catch (OsitoPolar.ServiceRequests.Service.Shared.Domain.Exceptions.InvalidStatusTransitionException ex)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Invalid status transition", Detail = ex.Message });
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Conflict", Detail = "The service request was modified concurrently. Reload and retry." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating service request {ServiceRequestId}", serviceRequestId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Assigns a technician to a service request.
    /// </summary>
    [HttpPut("{serviceRequestId:int}/technician")]
    [HttpPut("{serviceRequestId:int}/assign-technician")]
    [RequireRoles("provider", "admin", "service")]
    [SwaggerOperation(
        Summary = "Assign Technician to Service Request",
        Description = "Assigns a technician to a service request, updating its status to Accepted",
        OperationId = "AssignTechnicianToServiceRequest")]
    [SwaggerResponse(StatusCodes.Status200OK, "Technician assigned successfully", typeof(ServiceRequestResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid request or technician already assigned")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Service Request not found")]
    public async Task<IActionResult> AssignTechnician(int serviceRequestId, [FromBody] AssignTechnicianToServiceRequestResource resource)
    {
        try
        {
            var command = AssignTechnicianToServiceRequestCommandFromResourceAssembler.ToCommandFromResource(serviceRequestId, resource);
            var updatedServiceRequest = await _serviceRequestCommandService.Handle(command);

            if (updatedServiceRequest == null)
            {
                return NotFound(new { message = "Service request not found" });
            }

            var updatedResource = ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(updatedServiceRequest);
            return Ok(updatedResource);
        }
        catch (OsitoPolar.ServiceRequests.Service.Shared.Domain.Exceptions.InvalidStatusTransitionException ex)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Invalid status transition", Detail = ex.Message });
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Conflict", Detail = "The service request was modified concurrently. Reload and retry." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error assigning technician to service request {ServiceRequestId}", serviceRequestId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Adds customer feedback to a resolved service request.
    /// </summary>
    [HttpPut("{serviceRequestId:int}/feedback")]
    [SwaggerOperation(
        Summary = "Add Customer Feedback to Service Request",
        Description = "Adds a customer feedback rating (1-5) to a resolved service request",
        OperationId = "AddCustomerFeedbackToServiceRequest")]
    [SwaggerResponse(StatusCodes.Status200OK, "Feedback added successfully", typeof(ServiceRequestResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid rating or service request not resolved")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Service Request not found")]
    public async Task<IActionResult> AddCustomerFeedback(int serviceRequestId, [FromBody] AddCustomerFeedbackToServiceRequestResource resource)
    {
        var accessError = await DenyUnlessWriter(serviceRequestId);
        if (accessError != null) return accessError;
        try
        {
            var command = AddCustomerFeedbackToServiceRequestCommandFromResourceAssembler.ToCommandFromResource(serviceRequestId, resource);
            var updatedServiceRequest = await _serviceRequestCommandService.Handle(command);

            if (updatedServiceRequest == null)
            {
                return NotFound(new { message = "Service request not found" });
            }

            var updatedResource = ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(updatedServiceRequest);
            return Ok(updatedResource);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding feedback to service request {ServiceRequestId}", serviceRequestId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Updates the status of a service request (reject or cancel).
    /// </summary>
    [HttpPut("{serviceRequestId:int}/status")]
    [SwaggerOperation(
        Summary = "Update Service Request Status (Reject/Cancel)",
        Description = "Updates the status of a service request to 'rejected' or 'cancelled'",
        OperationId = "UpdateServiceRequestStatus")]
    [SwaggerResponse(StatusCodes.Status200OK, "Service Request status updated successfully", typeof(ServiceRequestResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid status or transition")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Service Request not found")]
    public async Task<IActionResult> UpdateServiceRequestStatus(int serviceRequestId, [FromBody] UpdateServiceRequestStatusResource resource)
    {
        var accessError = await DenyUnlessWriter(serviceRequestId);
        if (accessError != null) return accessError;
        try
        {
            var status = resource?.NewStatus;
            if (string.IsNullOrWhiteSpace(status))
            {
                return BadRequest(new { message = "Status is required. Use 'rejected' or 'cancelled'." });
            }

            if (status.Equals("rejected", StringComparison.OrdinalIgnoreCase))
            {
                var command = new RejectServiceRequestCommand(serviceRequestId);
                var serviceRequest = await _serviceRequestCommandService.Handle(command);
                if (serviceRequest == null)
                    return NotFound(new { message = "Service request not found" });

                var updatedResource = ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(serviceRequest);
                return Ok(updatedResource);
            }
            else if (status.Equals("cancelled", StringComparison.OrdinalIgnoreCase) || status.Equals("canceled", StringComparison.OrdinalIgnoreCase))
            {
                var command = new CancelServiceRequestCommand(serviceRequestId);
                var serviceRequest = await _serviceRequestCommandService.Handle(command);
                if (serviceRequest == null)
                    return NotFound(new { message = "Service request not found" });

                var updatedResource = ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(serviceRequest);
                return Ok(updatedResource);
            }
            else
            {
                return BadRequest(new { message = "Invalid status value. Use 'rejected' or 'cancelled'." });
            }
        }
        catch (OsitoPolar.ServiceRequests.Service.Shared.Domain.Exceptions.InvalidStatusTransitionException ex)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Invalid status transition", Detail = ex.Message });
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Conflict", Detail = "The service request was modified concurrently. Reload and retry." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating status for service request {ServiceRequestId}", serviceRequestId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>Provider (or admin) rejects a pending service request. Frontend alias of PUT status=rejected.</summary>
    [HttpPut("{serviceRequestId:int}/reject")]
    [RequireRoles("provider", "admin", "service")]
    [SwaggerOperation(Summary = "Reject Service Request", OperationId = "RejectServiceRequest")]
    public async Task<IActionResult> RejectServiceRequest(int serviceRequestId)
    {
        var sr = await _serviceRequestCommandService.Handle(new RejectServiceRequestCommand(serviceRequestId));
        if (sr == null) return NotFoundProblem();
        return Ok(ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(sr));
    }

    /// <summary>Requester (or assigned provider / admin) cancels a service request.</summary>
    [HttpPut("{serviceRequestId:int}/cancel")]
    [SwaggerOperation(Summary = "Cancel Service Request", OperationId = "CancelServiceRequest")]
    public async Task<IActionResult> CancelServiceRequest(int serviceRequestId)
    {
        var (sr, error) = await LoadForCancel(serviceRequestId);
        if (error != null) return error;
        var cancelled = await _serviceRequestCommandService.Handle(new CancelServiceRequestCommand(serviceRequestId));
        return Ok(ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(cancelled!));
    }

    /// <summary>Soft delete: the owner cancels their own request, only while it is still pending.</summary>
    [HttpDelete("{serviceRequestId:int}")]
    [SwaggerOperation(Summary = "Delete (cancel) pending Service Request", OperationId = "DeleteServiceRequest")]
    public async Task<IActionResult> DeleteServiceRequest(int serviceRequestId)
    {
        var (sr, error) = await LoadForCancel(serviceRequestId);
        if (error != null) return error;
        if (sr!.Status != EServiceRequestStatus.Pending)
            return Problem(409, "Conflict", "Only pending service requests can be deleted.");
        var cancelled = await _serviceRequestCommandService.Handle(new CancelServiceRequestCommand(serviceRequestId));
        return Ok(ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(cancelled!));
    }

    private async Task<(ServiceRequest?, IActionResult?)> LoadForCancel(int serviceRequestId)
    {
        var caller = HttpContext.GetCaller();
        if (caller == null) return (null, Problem(401, "Unauthorized", null));
        var sr = await _serviceRequestRepository.FindByIdAsync(serviceRequestId);
        if (sr == null) return (null, NotFoundProblem());
        if (!caller.IsPrivileged())
        {
            var isRequester = caller.Role.Equals(Roles.Owner, StringComparison.OrdinalIgnoreCase)
                && await _profilesFacade.FetchOwnerIdByUserId(caller.Id) is var ownerId && ownerId != 0 && ownerId == sr.ClientId;
            var isProvider = !isRequester && caller.Role.Equals(Roles.Provider, StringComparison.OrdinalIgnoreCase)
                && await _profilesFacade.FetchRenterProviderIdByUserId(caller.Id) is var providerId && providerId != 0 && providerId == sr.CompanyId;
            if (!isRequester && !isProvider)
                return (null, Problem(403, "Forbidden", "You cannot modify this service request."));
        }
        return (sr, null);
    }

    /// <summary>Privileged callers pass; everyone else must be the requesting owner or the assigned provider (404 if missing).</summary>
    private async Task<IActionResult?> DenyUnlessWriter(int serviceRequestId)
    {
        var caller = HttpContext.GetCaller();
        if (caller == null) return Problem(401, "Unauthorized", null);
        if (caller.IsPrivileged()) return null;
        return (await LoadForCancel(serviceRequestId)).Item2;
    }

    /// <summary>403 unless the caller is privileged, the requesting owner, the assigned provider, or (optionally) a provider looking at a pending request.</summary>
    private async Task<IActionResult?> DenyUnlessParticipant(ServiceRequest sr, bool pendingVisibleToProviders = false)
    {
        var caller = HttpContext.GetCaller();
        if (caller == null) return Problem(401, "Unauthorized", null);
        if (caller.IsPrivileged()) return null;
        if (caller.Role.Equals(Roles.Owner, StringComparison.OrdinalIgnoreCase)
            && await _profilesFacade.FetchOwnerIdByUserId(caller.Id) is var ownerId && ownerId != 0 && ownerId == sr.ClientId)
            return null;
        if (caller.Role.Equals(Roles.Provider, StringComparison.OrdinalIgnoreCase)
            && await _profilesFacade.FetchRenterProviderIdByUserId(caller.Id) is var providerId && providerId != 0
            && (providerId == sr.CompanyId || (pendingVisibleToProviders && sr.Status == EServiceRequestStatus.Pending)))
            return null;
        return Problem(403, "Forbidden", "You cannot access this service request.");
    }

    private ObjectResult Problem(int status, string title, string? detail) =>
        new(new ProblemDetails { Status = status, Title = title, Detail = detail }) { StatusCode = status };

    private ObjectResult NotFoundProblem() => Problem(404, "Not found", "Service request not found.");

    // ==========================================
    // MARKETPLACE ENDPOINTS (Uber-style system)
    // ==========================================

    /// <summary>
    /// Get all available service requests in the marketplace (Providers only)
    /// Shows all pending requests that Providers can accept
    /// </summary>
    [HttpGet("marketplace")]
    [SwaggerOperation(
        Summary = "Get Available Service Requests (Marketplace)",
        Description = "Returns all pending service requests that Providers can accept. Similar to Uber - shows all available requests waiting for a provider.",
        OperationId = "GetMarketplaceServiceRequests")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of available service requests")]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "Only Providers can access the marketplace")]
    public async Task<IActionResult> GetMarketplaceServiceRequests([FromQuery] int userId = 0)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;
        if (userId == 0) userId = HttpContext.GetCaller()!.Id;

        try
        {
            // Verify user is a Provider
            var providerId = await _profilesFacade.FetchRenterProviderIdByUserId(userId);
            if (providerId == 0)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Only Providers can access the marketplace" });

            _logger.LogInformation("[Marketplace] Provider {ProviderId} requesting marketplace", providerId);

            // Get all pending service requests
            var pendingRequests = await _serviceRequestRepository.FindByStatusAsync(EServiceRequestStatus.Pending);

            // Enrich with equipment details
            var enrichedRequests = new List<object>();
            foreach (var request in pendingRequests)
            {
                var equipmentExists = await _equipmentFacade.EquipmentExists(request.EquipmentId);
                object? equipment = equipmentExists ? new { id = request.EquipmentId } : null;

                enrichedRequests.Add(new
                {
                    id = request.Id,
                    orderNumber = request.OrderNumber,
                    title = request.Title,
                    description = request.Description,
                    issueDetails = request.IssueDetails,
                    requestTime = request.RequestTime,
                    status = SnakeCase.Of(request.Status),
                    priority = SnakeCase.Of(request.Priority),
                    urgency = SnakeCase.Of(request.Urgency),
                    isEmergency = request.IsEmergency,
                    serviceType = request.ServiceType.ToString(),
                    scheduledDate = request.ScheduledDate,
                    timeSlot = request.TimeSlot,
                    serviceAddress = request.ServiceAddress,
                    equipmentId = request.EquipmentId,
                    equipment = equipment
                });
            }

            _logger.LogInformation("[Marketplace] Returning {Count} pending service requests", enrichedRequests.Count);
            return Ok(enrichedRequests);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Marketplace] Error getting marketplace requests");
            return Problem(500, "Internal server error", "An unexpected error occurred.");
        }
    }

    /// <summary>
    /// Provider accepts a service request from the marketplace
    /// First provider to accept gets assigned (atomic operation)
    /// </summary>
    [HttpPost("{serviceRequestId:int}/accept")]
    [SwaggerOperation(
        Summary = "Accept Service Request (Provider)",
        Description = "Provider accepts a pending service request. First provider to accept gets assigned. Similar to Uber driver accepting a ride.",
        OperationId = "AcceptServiceRequest")]
    [SwaggerResponse(StatusCodes.Status200OK, "Service request accepted successfully")]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Service request already assigned or invalid")]
    [SwaggerResponse(StatusCodes.Status403Forbidden, "Only Providers can accept service requests")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Service request not found")]
    public async Task<IActionResult> AcceptServiceRequest(int serviceRequestId, [FromBody] AcceptServiceRequestResource resource)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(resource.UserId);
        if (denied != null) return denied;
        var acceptingUserId = resource.UserId > 0 && HttpContext.GetCaller()!.IsPrivileged()
            ? resource.UserId
            : HttpContext.GetCaller()!.Id;

        try
        {
            // Verify user is a Provider
            var providerId = await _profilesFacade.FetchRenterProviderIdByUserId(acceptingUserId);
            if (providerId == 0)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Only Providers can accept service requests" });

            _logger.LogInformation("[Accept] Provider {ProviderId} attempting to accept service request {ServiceRequestId}",
                providerId, serviceRequestId);

            // Try to accept the service request (atomic operation)
            var command = new AcceptServiceRequestCommand(serviceRequestId, providerId);
            var serviceRequest = await _serviceRequestCommandService.Handle(command);

            if (serviceRequest == null)
            {
                _logger.LogWarning("[Accept] Service request {ServiceRequestId} already accepted by another provider", serviceRequestId);
                return Conflict(new ProblemDetails
                {
                    Status = 409, Title = "Conflict",
                    Detail = "Service request is no longer available (already accepted by another provider)"
                });
            }

            _logger.LogInformation("[Accept] Service request {ServiceRequestId} successfully accepted by provider {ProviderId}",
                serviceRequestId, providerId);

            var responseResource = ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(serviceRequest);
            return Ok(new
            {
                success = true,
                message = "Service request accepted successfully! You can now start working on it.",
                serviceRequest = responseResource
            });
        }
        catch (OsitoPolar.ServiceRequests.Service.Shared.Domain.Exceptions.InvalidStatusTransitionException ex)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Invalid status transition", Detail = ex.Message });
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Conflict", Detail = "The service request was modified concurrently. Reload and retry." });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "Conflict", Detail = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Accept] Error accepting service request {ServiceRequestId}", serviceRequestId);
            return Problem(500, "Internal server error", "An unexpected error occurred.");
        }
    }
}

/// <summary>
/// Resource for accepting a service request
/// </summary>
public record AcceptServiceRequestResource
{
    public int UserId { get; init; }
}
