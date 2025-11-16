using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using MySql.EntityFrameworkCore.Extensions;
using OsitoPolar.ServiceRequests.Service.Domain.Repositories;
using OsitoPolar.ServiceRequests.Service.Domain.Services;
using OsitoPolar.ServiceRequests.Service.Application.Internal.CommandServices;
using OsitoPolar.ServiceRequests.Service.Application.Internal.QueryServices;
using OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.ServiceRequests.Service.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Interfaces.ASP.Configuration;
using MassTransit;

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

// ✅ HTTP Facades for Microservices Communication
var profilesServiceUrl = builder.Configuration["ServiceUrls:Profiles"] ?? "http://profiles-service:8080";
builder.Services.AddHttpClient<IProfilesHttpFacade, ProfilesHttpFacade>(client =>
{
    client.BaseAddress = new Uri(profilesServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
});

var equipmentServiceUrl = builder.Configuration["ServiceUrls:Equipment"] ?? "http://equipment-service:8080";
builder.Services.AddHttpClient<IEquipmentHttpFacade, EquipmentHttpFacade>(client =>
{
    client.BaseAddress = new Uri(equipmentServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
});

var notificationsServiceUrl = builder.Configuration["ServiceUrls:Notifications"] ?? "http://notifications-service:8080";
builder.Services.AddHttpClient<INotificationsHttpFacade, NotificationsHttpFacade>(client =>
{
    client.BaseAddress = new Uri(notificationsServiceUrl);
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

// ===========================
// MassTransit + RabbitMQ Configuration
// ===========================
builder.Services.AddMassTransit(x =>
{
    // Configure RabbitMQ
    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitMqHost = builder.Configuration["RabbitMQ:Host"] ?? "localhost";
        var rabbitMqPort = builder.Configuration["RabbitMQ:Port"] ?? "5672";
        var rabbitMqUser = builder.Configuration["RabbitMQ:Username"] ?? "guest";
        var rabbitMqPass = builder.Configuration["RabbitMQ:Password"] ?? "guest";

        cfg.Host($"rabbitmq://{rabbitMqHost}:{rabbitMqPort}", h =>
        {
            h.Username(rabbitMqUser);
            h.Password(rabbitMqPass);
        });

        // Configure message retry policy
        cfg.UseMessageRetry(r => r.Incremental(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)));

        // Auto-configure all consumers
        cfg.ConfigureEndpoints(context);
    });
});

Console.WriteLine("✅ MassTransit + RabbitMQ configured for ServiceRequests Service");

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
