namespace OsitoPolar.ServiceRequests.Service.Shared.Domain.Exceptions;

/// <summary>Raised by an aggregate when a status change is not in its transition table (mapped to HTTP 409).</summary>
public class InvalidStatusTransitionException(string entity, string from, string to)
    : InvalidOperationException($"{entity} cannot move from {from} to {to}.")
{
    public string From { get; } = from;
    public string To { get; } = to;
}
