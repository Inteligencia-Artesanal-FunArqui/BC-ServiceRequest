using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Queries;
using OsitoPolar.ServiceRequests.Service.Domain.Services;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Resources;
using OsitoPolar.ServiceRequests.Service.Interfaces.REST.Transform;
using Swashbuckle.AspNetCore.Annotations;
using OsitoPolar.ServiceRequests.Service.Domain.Model.Commands;
using OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL;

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
    private readonly IProfilesContextFacade _profilesFacade;
    private readonly IEquipmentContextFacade _equipmentFacade;
    private readonly ILogger<ServiceRequestsController> _logger;

    public ServiceRequestsController(
        IServiceRequestCommandService serviceRequestCommandService,
        IServiceRequestQueryService serviceRequestQueryService,
        IProfilesContextFacade profilesFacade,
        IEquipmentContextFacade equipmentFacade,
        ILogger<ServiceRequestsController> logger)
    {
        _serviceRequestCommandService = serviceRequestCommandService;
        _serviceRequestQueryService = serviceRequestQueryService;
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
            // For Phase 2: Get userId from ReportedByUserId (later this will come from JWT token)
            if (!resource.ReportedByUserId.HasValue || resource.ReportedByUserId.Value <= 0)
            {
                return BadRequest(new { message = "ReportedByUserId is required" });
            }

            var userId = resource.ReportedByUserId.Value;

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

            var createServiceRequestCommand = CreateServiceRequestCommandFromResourceAssembler.ToCommandFromResource(resource);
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
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }

    /// <summary>
    /// Gets all service requests in the system.
    /// For Phase 2, returns all requests (later filtered by authentication)
    /// </summary>
    [HttpGet]
    [SwaggerOperation(
        Summary = "Get All Service Requests",
        Description = "Returns a list of all service requests",
        OperationId = "GetAllServiceRequests")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of service requests", typeof(IEnumerable<ServiceRequestResource>))]
    public async Task<IActionResult> GetAllServiceRequests()
    {
        try
        {
            var getAllServiceRequestsQuery = new GetAllServiceRequestsQuery();
            var serviceRequests = await _serviceRequestQueryService.Handle(getAllServiceRequestsQuery);

            var resources = serviceRequests.Select(ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity).ToList();
            return Ok(resources);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching all service requests");
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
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

            var resource = ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity(serviceRequest);
            return Ok(resource);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching service request {ServiceRequestId}", serviceRequestId);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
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

            var resources = serviceRequests.Select(ServiceRequestResourceFromEntityAssembler.ToResourceFromEntity).ToList();
            return Ok(resources);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching service requests for equipment {EquipmentId}", equipmentId);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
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
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating service request {ServiceRequestId}", serviceRequestId);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }

    /// <summary>
    /// Assigns a technician to a service request.
    /// </summary>
    [HttpPut("{serviceRequestId:int}/technician")]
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
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error assigning technician to service request {ServiceRequestId}", serviceRequestId);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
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
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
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
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating status for service request {ServiceRequestId}", serviceRequestId);
            return StatusCode(500, new { message = "Internal server error", error = ex.Message });
        }
    }
}
