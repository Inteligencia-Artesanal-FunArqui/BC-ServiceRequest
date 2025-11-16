namespace OsitoPolar.ServiceRequests.Service.Shared.Domain.Model;

/// <summary>
/// Simple User class for authentication context
/// This is populated by authentication middleware
/// </summary>
public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
}
