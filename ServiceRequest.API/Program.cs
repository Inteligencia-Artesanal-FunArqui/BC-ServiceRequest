using OsitoPolar.Shared.Caching;
using OsitoPolar.Shared.Resilience;
using OsitoPolar.Shared.Health;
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
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Tokens.JWT.Configuration;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Tokens.JWT.Services;
using OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Pipeline.Middleware.Extensions;
using MassTransit;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// CORS Configuration
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAllPolicy",
        policy => policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader()
            .WithExposedHeaders("Retry-After"));
});

// Database Configuration
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings__DefaultConnection is not configured (set it via environment).");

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

// JWT Token Configuration - Must use same secret as IAM Service
builder.Services.Configure<TokenSettings>(builder.Configuration.GetSection("TokenSettings"));
if (string.IsNullOrWhiteSpace(builder.Configuration["TokenSettings:Secret"]))
    throw new InvalidOperationException("TokenSettings__Secret is not configured (set it via environment).");
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddTransient<ServiceTokenHandler>();

// Dependency Injection - Repositories
builder.Services.AddScoped<OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Inbox.IInbox, OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Inbox.EfInbox>();
OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Idempotency.IdempotencyExtensions.AddIdempotency(builder.Services);
builder.Services.AddScoped<IServiceRequestRepository, ServiceRequestRepository>();

// Dependency Injection - Shared Services
builder.Services.AddScoped<OsitoPolar.ServiceRequests.Service.Shared.Domain.Repositories.IUnitOfWork, OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Persistence.EFC.Repositories.UnitOfWork>();

// NOTE: Using MassTransit for event-driven communication instead of local EventBus
// Local IEventBus is no longer needed - consumers registered in MassTransit configuration below

// Dependency Injection - Services
builder.Services.AddScoped<IServiceRequestCommandService, ServiceRequestCommandService>();
builder.Services.AddScoped<IServiceRequestQueryService, ServiceRequestQueryService>();

// ✅ HTTP Facades for Microservices Communication
var profilesServiceUrl = builder.Configuration["ServiceUrls:Profiles"] ?? "http://profiles-service:8080";
builder.Services.AddHttpClient<IProfilesHttpFacade, OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http.ProfilesHttpFacade>(client =>
{
    client.BaseAddress = new Uri(profilesServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

// Register IProfilesContextFacade for controllers
builder.Services.AddHttpClient<OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL.IProfilesContextFacade,
    OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.ProfilesHttpFacade>(client =>
{
    client.BaseAddress = new Uri(profilesServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

var equipmentServiceUrl = builder.Configuration["ServiceUrls:Equipment"] ?? "http://equipment-service:8080";
builder.Services.AddHttpClient<IEquipmentHttpFacade, OsitoPolar.ServiceRequests.Service.Infrastructure.External.Http.EquipmentHttpFacade>(client =>
{
    client.BaseAddress = new Uri(equipmentServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

// Register IEquipmentContextFacade for controllers
builder.Services.AddHttpClient<OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL.IEquipmentContextFacade,
    OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.EquipmentHttpFacade>(client =>
{
    client.BaseAddress = new Uri(equipmentServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

var notificationsServiceUrl = builder.Configuration["ServiceUrls:Notifications"] ?? "http://notifications-service:8080";
builder.Services.AddHttpClient<INotificationsHttpFacade, NotificationsHttpFacade>(client =>
{
    client.BaseAddress = new Uri(notificationsServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

builder.Services.AddHttpClient<OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL.IWorkOrdersContextFacade,
    OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.WorkOrdersHttpFacade>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:WorkOrdersService"]!);
    client.Timeout = TimeSpan.FromSeconds(30);
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

builder.Services.AddHttpClient<OsitoPolar.ServiceRequests.Service.Shared.Interfaces.ACL.INotificationsContextFacade,
    OsitoPolar.ServiceRequests.Service.ServiceRequests.Application.ACL.Services.NotificationsHttpFacade>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:NotificationsService"]!);
    client.Timeout = TimeSpan.FromSeconds(30);
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

// ===========================
// MassTransit + RabbitMQ Configuration
// ===========================
builder.Services.AddMassTransit(x =>
{
    // One queue per service+consumer ("servicerequests-<Message>"): the default name is the consumer class name, so two services with a same-named consumer would compete for one queue and split the messages.
    x.SetEndpointNameFormatter(new DefaultEndpointNameFormatter("servicerequests-", includeNamespace: false));

    // Register Event Consumers
    x.AddConsumer<OsitoPolar.ServiceRequests.Service.Application.EventHandlers.WorkOrderCompletedEventConsumer>();

    // Configure RabbitMQ
    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitMqHost = builder.Configuration["RabbitMQ:Host"] ?? "localhost";
        var rabbitMqPort = builder.Configuration["RabbitMQ:Port"] ?? "5672";
        var rabbitMqUser = builder.Configuration["RabbitMQ:Username"] ?? "guest";
        var rabbitMqPass = builder.Configuration["RabbitMQ:Password"] is { Length: > 0 } rmqPass ? rmqPass : "guest";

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
})
    .AddJsonOptions(o => OsitoPolar.ServiceRequests.Service.Shared.Contracts.ApiJson.Configure(o.JsonSerializerOptions));
OsitoPolar.ServiceRequests.Service.Shared.Contracts.ApiContractExtensions.AddApiContract(builder.Services);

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

builder.Services.AddOsitoHealth().AddDbContextReadyCheck<ServiceRequestsDbContext>();

builder.Services.AddLookupCache();

var app = builder.Build();

// Verify database connection on startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<ServiceRequestsDbContext>();
    try
    {
        if (builder.Configuration.GetValue<bool>("Database:UseMigrations")) context.Database.Migrate(); // baseline first, see SCHEMA-CHANGES.md
        else
        {
            context.Database.EnsureCreated();
            // Databases created by an older model never get new tables/columns from EnsureCreated: add them (additive, idempotent, never throws).
            if (builder.Configuration.GetValue("Database:AutoUpgrade", true))
                OsitoPolar.Shared.Schema.SchemaUpgrader.UpgradeAsync(context, scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SchemaUpgrader")).GetAwaiter().GetResult();
        }
        Console.WriteLine("✅ Database connection successful and schema ensured");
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

OsitoPolar.ServiceRequests.Service.Shared.Contracts.ApiContractExtensions.UseApiExceptionHandler(app);
app.UseCors("AllowAllPolicy");

// JWT Authorization Middleware - validates tokens and sets HttpContext.Items["User"]
app.UseRequestAuthorization();

// Optional Idempotency-Key on POST (after auth so the caller is known)
OsitoPolar.ServiceRequests.Service.Shared.Infrastructure.Idempotency.IdempotencyExtensions.UseIdempotency(app,
    ctx => (ctx.Items["User"] as OsitoPolar.ServiceRequests.Service.Shared.Domain.Model.User)?.Id ?? 0);

app.UseAuthorization();

app.MapControllers();
app.MapOsitoHealth();

Console.WriteLine("🚀 ServiceRequests Service running on port 5005");

app.Run();
