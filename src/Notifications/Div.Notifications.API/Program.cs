using System.Security.Claims;
using Div.Common.Infrastructure;
using Div.Common.Localization;
using Div.Common.Models;
using Div.Common.Services.Auth;
using Div.Notifications.Application.Services;
using Div.Notifications.Domain.Repositories;
using Div.Notifications.Infrastructure.Data;
using Div.Notifications.Infrastructure.Repositories;
using Div.Notifications.Infrastructure.Senders;
using Div.Notifications.Infrastructure.Settings;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("Smtp"));
builder.Services.Configure<TelegramSettings>(builder.Configuration.GetSection("Telegram"));
builder.Services.AddOptions<SmtpSettings>()
    .Bind(builder.Configuration.GetSection("Smtp"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<TelegramSettings>()
    .Bind(builder.Configuration.GetSection("Telegram"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddDbContext<NotificationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("NotificationsDb")));

builder.Services.AddScoped<ITelegramUserRepository, TelegramUserRepository>();
builder.Services.AddScoped<ITelegramService, TelegramService>();
builder.Services.AddScoped<IDateTimeProvider, DateTimeProvider>();

builder.Services.AddSingleton<EmailNotificationSender>();
builder.Services.AddSingleton<TelegramNotificationSender>();
builder.Services.AddHttpClient();

builder.Services.AddCustomLocalization();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Keycloak:Authority"]
            ?? throw new InvalidOperationException("Keycloak:Authority configuration is required for authentication.");
        options.RequireHttpsMetadata = false;

        var validAudiences = new[]
        {
            builder.Configuration["Keycloak:Audience"],
            builder.Configuration["Keycloak:Resource"],
            builder.Configuration["Keycloak:ClientId"]
        }.Where(a => !string.IsNullOrWhiteSpace(a)).ToArray();

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateAudience = validAudiences.Length != 0,
            ValidAudiences = validAudiences,
            RoleClaimType = ClaimTypes.Role
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(nameof(UserRole.Admin), policy => policy.RequireRole("admin"))
    .AddPolicy(nameof(UserRole.Manager), policy => policy.RequireRole("manager"))
    .AddPolicy(nameof(UserRole.User), policy => policy.RequireRole("user"));

builder.Services.AddScoped<IClaimsTransformation, KeycloakRoleClaimsTransformation>();

builder.Services.AddControllers();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<NotificationDbContext>("notifications-db");

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader();
    });
});

builder.Services.AddOpenApiDocument();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseCors("AllowAll");
    app.UseOpenApi();
    app.UseSwaggerUi();
}

app.UseHttpsRedirection();

app.UseCustomLocalization();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
