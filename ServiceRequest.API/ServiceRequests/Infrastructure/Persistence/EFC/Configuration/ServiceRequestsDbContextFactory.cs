using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Configuration;

/// <summary>Used only by "dotnet ef" (no DB connection is made to scaffold migrations).</summary>
public class ServiceRequestsDbContextFactory : IDesignTimeDbContextFactory<ServiceRequestsDbContext>
{
    public ServiceRequestsDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("DESIGN_TIME_CONNECTION")
                   ?? "Server=localhost;Database=design;User=design;Password=design";
        var b = new DbContextOptionsBuilder<ServiceRequestsDbContext>();
        b.UseMySQL(conn);
        return new ServiceRequestsDbContext(b.Options);
    }
}
