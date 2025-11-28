using System.Security.Claims;
using Div.Common.Infrastructure;
using Div.Common.Extensions;
using Div.Common.Localization;
using Div.Common.Models;
using Div.Common.Services.Auth;
using Div.Files.API.Authorization;
using Div.Files.API.Middleware;
using Div.Files.Application.Services;
using Div.Files.Application.Settings;
using Div.Files.Domain.Interfaces;
using Div.Files.Infrastructure.Data;
using Div.Files.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Minio;
using Minio.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddDbContext<FileDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("FilesDb")));

builder.Services.AddCommon<FileDbContext>(builder.Configuration);
builder.Services.AddCustomHealthChecks<FileDbContext>(builder.Configuration);

builder.Services.AddMinio(options =>
{
    options.Endpoint = builder.Configuration["MinIO:Endpoint"]!;
    options.AccessKey = builder.Configuration["MinIO:AccessKey"]!;
    options.SecretKey = builder.Configuration["MinIO:SecretKey"]!;
    options.ConfigureClient(client => client.WithSSL(false));
});

builder.Services.AddScoped<FileService>();
builder.Services.AddScoped<TextExtractionService>();
builder.Services.AddScoped<IOcrService, OcrService>();
builder.Services.AddScoped<IFileRepository, FileRepository>();
builder.Services.AddScoped<IDateTimeProvider, DateTimeProvider>();

builder.Services.AddOptions<FileTopicsOptions>()
    .Bind(builder.Configuration.GetSection("FileTopics"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddTransient<GlobalExceptionHandler>();

builder.Services.AddScoped<IFileStorage>(options =>
{
    var minioClient = options.GetRequiredService<IMinioClient>();
    var logger = options.GetRequiredService<ILogger<S3MinioFileStorage>>();
    return new S3MinioFileStorage(minioClient, builder.Configuration["MinIO:BucketName"]!, logger);
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Keycloak:Authority"];
        options.RequireHttpsMetadata = false;
        var validAudiences = new[]
        {
            builder.Configuration["Keycloak:Audience"],
            builder.Configuration["Keycloak:Resource"],
            builder.Configuration["Keycloak:ClientId"]
        }.Where(a => !string.IsNullOrWhiteSpace(a));

        var validAudiencesArray = validAudiences as string[] ?? validAudiences.ToArray();
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateAudience = validAudiencesArray.Length != 0,
            ValidAudiences = validAudiencesArray,
            RoleClaimType = ClaimTypes.Role
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(nameof(UserRole.Admin), policy => policy.RequireRole("admin"))
    .AddPolicy(nameof(UserRole.Manager), policy => policy.RequireRole("manager"))
    .AddPolicy(nameof(UserRole.User), policy => policy.RequireRole("user"))
    .AddPolicy("FileOwnership", policy => policy.Requirements.Add(new FileOwnershipRequirement()));

builder.Services.AddScoped<IClaimsTransformation, KeycloakRoleClaimsTransformation>();
builder.Services.AddScoped<IAuthorizationHandler, FileOwnershipHandler>();

builder.Services.AddCustomLocalization();

builder.Services.AddControllers();
builder.Services.AddOpenApiDocument();

var app = builder.Build();

// IMPORTANT: UseCustomLocalization must be one of the first middleware in the pipeline
// to ensure error responses are intercepted and localized
app.UseCustomLocalization();
app.UseMiddleware<GlobalExceptionHandler>();

if (app.Environment.IsDevelopment())
{
    app.UseOpenApi();
    app.UseSwaggerUi();
}

// Global unhandled exception handler
// Add a final safety net for any unhandled exceptions
AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    var exception = (Exception)eventArgs.ExceptionObject;
    logger.LogCritical(exception, "Unhandled domain exception occurred. Terminating: {IsTerminating}", eventArgs.IsTerminating);
};

TaskScheduler.UnobservedTaskException += (sender, eventArgs) =>
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogCritical(eventArgs.Exception, "Unobserved task exception occurred");
    eventArgs.SetObserved();
};

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FileDbContext>();
    await db.Database.MigrateAsync();
}

app.Run();
