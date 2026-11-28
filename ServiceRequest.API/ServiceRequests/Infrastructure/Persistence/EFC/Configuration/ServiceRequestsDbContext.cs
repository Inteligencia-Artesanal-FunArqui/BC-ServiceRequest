using Microsoft.EntityFrameworkCore;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Idempotency;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Inbox;
using EntityFrameworkCore.CreatedUpdatedDate.Extensions;
using OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Persistence.EFC.Configuration.Extensions;

namespace OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Configuration;

/// <summary>
/// Service Requests Bounded Context database context
/// </summary>
public class ServiceRequestsDbContext(DbContextOptions<ServiceRequestsDbContext> options) : DbContext(options)
{
    protected override void OnConfiguring(DbContextOptionsBuilder builder)
    {
        // Add the created and updated interceptor
        builder.AddCreatedUpdatedInterceptor();
        base.OnConfiguring(builder);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Apply Service Requests context configuration
        builder.ApplyServiceRequestConfiguration();
        builder.ApplyInboxConfiguration();
        builder.ApplyIdempotencyConfiguration();

        // Apply snake_case naming convention
        builder.UseSnakeCaseNamingConvention();
    }
}
