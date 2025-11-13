using Microsoft.EntityFrameworkCore;
using OsitoPolar.ServiceRequests.Service.Shared.Domain.Repositories;

namespace OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Persistence.EFC.Repositories;

public class UnitOfWork(DbContext context) : IUnitOfWork
{
    /// <inheritdoc />
    public async Task CompleteAsync()
    {
        await context.SaveChangesAsync();
    }
}