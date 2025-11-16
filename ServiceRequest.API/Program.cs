using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using MySql.EntityFrameworkCore.Extensions;
using OsitoPolar.ServiceRequests.Service.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Domain.Services;
using OsitoPolar.ServiceRequests.Service.Application.Internal.CommandServices;
using OsitoPolar.ServiceRequests.Service.Application.Internal.QueryServices;
using OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Interfaces.ASP.Configuration;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// CORS Configuration
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAllPolicy",
        policy => policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader());
});

// Database Configuration
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

builder.Services.AddDbContext<ServiceRequestsDbContext>(options =>
{
    if (connectionString != null)
    {
        options.UseMySQL(connectionString)
            .EnableSensitiveDataLogging()
            .EnableDetailedErrors();
    }
});

// CRITICAL: Register DbContext as base class for UnitOfWork and BaseRepository
// Without this, you'll get error: "Unable to resolve service for type 'Microsoft.EntityFrameworkCore.DbContext'"
builder.Services.AddScoped<DbContext>(provider => provider.GetRequiredService<ServiceRequestsDbContext>());

// Dependency Injection - Repositories
builder.Services.AddScoped<IServiceRequestRepository, ServiceRequestRepository>();

// Dependency Injection - Shared Services
builder.Services.AddScoped<OsitoPolar.ServiceRequests.Service.Shared.Domain.Repositories.IUnitOfWork, OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Persistence.EFC.Repositories.UnitOfWork>();

// TODO: Re-enable EventBus when event handlers are implemented
// builder.Services.AddScoped<OsitoPolar.ServiceRequests.Service.Shared.Domain.Services.IEventBus, OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.EventBus.CortexEventBus>();

// Dependency Injection - Services
builder.Services.AddScoped<IServiceRequestCommandService, ServiceRequestCommandService>();
builder.Services.AddScoped<IServiceRequestQueryService, ServiceRequestQueryService>();

// ✅ PHASE 2: HTTP Facades for Microservices Communication
builder.Services.AddHttpClient<OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL.IProfilesContextFacade,
    OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.ProfilesHttpFacade>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:ProfilesService"]!);
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient<OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL.IEquipmentContextFacade,
    OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.EquipmentHttpFacade>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:EquipmentService"]!);
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient<OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL.IWorkOrdersContextFacade,
    OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.WorkOrdersHttpFacade>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:WorkOrdersService"]!);
    client.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddHttpClient<OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL.INotificationsContextFacade,
    OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.NotificationsHttpFacade>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:NotificationsService"]!);
    client.Timeout = TimeSpan.FromSeconds(30);
});

// Controllers
builder.Services.AddControllers(options =>
{
    options.Conventions.Add(new KebabCaseRouteNamingConvention());
});

// Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "OsitoPolar ServiceRequests Service API",
        Version = "v1",
        Description = "ServiceRequests Microservice - Service Request Management"
    });
    options.EnableAnnotations();
});

var app = builder.Build();

// Verify database connection on startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<ServiceRequestsDbContext>();
    try
    {
        context.Database.CanConnect();
        Console.WriteLine("✅ Database connection successful");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ Database connection failed: {ex.Message}");
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAllPolicy");

app.UseAuthorization();

app.MapControllers();

Console.WriteLine("🚀 ServiceRequests Service running on port 5005");

app.Run();
