using System.Net;
using System.Security.Claims;
using Div.Common.Extensions;
using Div.Common.Localization;
using Div.Common.Models;
using Div.Common.Services.Auth;
using Div.Common.Services.Outbox;
using Div.Common.Settings;
using Div.Identity.Application.Abstractions.Security;
using Div.Identity.Application.Services.Crypto;
using Div.Identity.Application.Services.Keycloak;
using Div.Identity.Application.Services.Throttling;
using Div.Identity.Application.Services.UserPasswordService;
using Div.Identity.Application.Services.Verification;
using Div.Identity.Application.Settings;
using Div.Identity.Domain.Keycloak;
using Div.Identity.Domain.Repositories;
using Div.Identity.Infrastructure.Data;
using Div.Identity.Infrastructure.Repositories;
using Div.Identity.Infrastructure.Security;
using Keycloak.AuthServices.Sdk;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSwag;
using NSwag.AspNetCore;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using Polly;
using Polly.Extensions.Http;
using System.Globalization;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("ocelot.json", false, true);

var filesApiUri = ResolveServiceUri(builder.Configuration, "files-api") ??
                  new Uri("http://localhost:5279");

builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["Routes:0:DownstreamScheme"] = filesApiUri.Scheme,
    ["Routes:0:DownstreamHostAndPorts:0:Host"] = filesApiUri.Host,
    ["Routes:0:DownstreamHostAndPorts:0:Port"] = filesApiUri.Port.ToString(CultureInfo.InvariantCulture)
});

builder.AddServiceDefaults();

builder.Services.AddDbContext<IdentityDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("IdentityDb"));
});

builder.Services.AddCommon<IdentityDbContext>(builder.Configuration);
builder.Services.AddCustomHealthChecks<IdentityDbContext>(builder.Configuration);

builder.Services.AddKeycloakAdminHttpClient(builder.Configuration);
builder.Services.AddOptions<KeycloakSettings>()
    .Bind(builder.Configuration.GetSection("Keycloak"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<IKeycloakTokenProvider, KeycloakTokenProvider>();
builder.Services.AddTransient<KeycloakAdminAuthHandler>();

builder.Services.AddHttpClient<IKeycloakAdminClient, KeycloakAdminClient>((sp, client) =>
    {
        var options = sp.GetRequiredService<IOptions<KeycloakSettings>>().Value;
        if (string.IsNullOrWhiteSpace(options.AdminBaseUrl))
        {
            throw new InvalidOperationException("Keycloak:AdminBaseUrl configuration is required.");
        }

        client.BaseAddress = new Uri(options.AdminBaseUrl);
        client.Timeout = TimeSpan.FromSeconds(30);
    })
    .AddHttpMessageHandler<KeycloakAdminAuthHandler>()
    .AddPolicyHandler(CreateRetryPolicy())
    .AddPolicyHandler(CreateCircuitBreakerPolicy());

builder.Services.AddHttpClient("KeycloakToken")
    .ConfigureHttpClient(client =>
    {
        client.Timeout = TimeSpan.FromSeconds(15);
    })
    .AddPolicyHandler(CreateRetryPolicy());

builder.Services.AddAuthentication()
    .AddKeycloakJwtBearer("keycloak", realm: builder.Configuration["Keycloak:Realm"]!,
        options =>
        {
            options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
            options.TokenValidationParameters = new TokenValidationParameters
            {
                RoleClaimType = ClaimTypes.Role,
                ValidateAudience = false
            };
        });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(nameof(UserRole.Admin), policy => policy.RequireRole("admin"))
    .AddPolicy(nameof(UserRole.Manager), policy => policy.RequireRole("manager"))
    .AddPolicy(nameof(UserRole.User), policy => policy.RequireRole("user"));

builder.Services.AddScoped<IClaimsTransformation, KeycloakRoleClaimsTransformation>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader();
    });
});

var redisSection = builder.Configuration.GetSection("Redis");
var redisConnection = builder.Configuration.GetConnectionString("redis") ??
                      redisSection.GetValue<string>("ConnectionString");

builder.Services.AddStackExchangeRedisCache(options =>
{
    var configuration = string.IsNullOrWhiteSpace(redisConnection)
        ? throw new InvalidOperationException("Redis connection string is required for distributed caching.")
        : ConfigurationOptions.Parse(redisConnection);

    var redisPassword = redisSection.GetValue<string>("Password");
    var redisSsl = redisSection.GetValue<bool?>("Ssl");

    if (!string.IsNullOrWhiteSpace(redisPassword))
    {
        configuration.Password = redisPassword;
    }

    if (redisSsl == true)
    {
        configuration.Ssl = true;
    }

    configuration.AbortOnConnectFail = false;
    options.ConfigurationOptions = configuration;
});

builder.Services.AddHealthChecks().AddRedis(
    redisConnection ?? throw new InvalidOperationException("Redis connection string is required for health checks."),
    name: "redis");

builder.Services.AddSingleton<IVerificationCodeStore, DistributedVerificationCodeStore>();
builder.Services.AddSingleton<IThrottleStore, DistributedThrottleStore>();
builder.Services.AddScoped<IKeycloakService, KeycloakService>();
builder.Services.AddScoped<IUserPasswordService>(factory =>
{
    var adaptee = new UserPasswordService(
        factory.GetRequiredService<IJwtProvider>(),
        factory.GetRequiredService<IUserRepository>(),
        factory.GetRequiredService<IOutboxService>(),
        factory.GetRequiredService<IKeycloakAdminClient>(),
        factory.GetRequiredService<IOptions<KeycloakSettings>>(),
        factory.GetRequiredService<IOptions<KafkaSettings>>(),
        factory.GetRequiredService<IOptions<ResetPasswordUrlOptions>>(),
        factory.GetRequiredService<ILogger<UserPasswordService>>());
    
    var decorator = new UserPasswordServiceCacheDecorator(
        adaptee,
        factory.GetRequiredService<IOptions<JwtOptions>>(),
        factory.GetRequiredService<IThrottleStore>(), 
        factory.GetRequiredService<ILogger<UserPasswordServiceCacheDecorator>>());
    
    return decorator;
});
builder.Services.AddOcelot(builder.Configuration);

builder.Services.AddSingleton<ICryptoRandomService, CryptoRandomService>();

builder.Services.AddOptions<ResetPasswordUrlOptions>()
    .Bind(builder.Configuration.GetSection("ResetPasswordUrlOptions"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection("JwtOptions"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<VerificationSettings>()
    .Bind(builder.Configuration.GetSection("VerificationSettings"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IJwtProvider, JwtProvider>();

builder.Services.AddControllers();

builder.Services.AddOpenApiDocument(document =>
{
    document.AddSecurity("Keycloak", new OpenApiSecurityScheme
    {
        Type = OpenApiSecuritySchemeType.OAuth2,
        Flows = new OpenApiOAuthFlows
        {
            ClientCredentials = new OpenApiOAuthFlow
            {
                TokenUrl = builder.Configuration["Keycloak:TokenUrl"],
                Scopes = new Dictionary<string, string>
                {
                    { "openid", "OpenID Connect" }
                }
            }
        }
    });
});

static IAsyncPolicy<HttpResponseMessage> CreateRetryPolicy()
    => HttpPolicyExtensions.HandleTransientHttpError()
        .OrResult(response => response.StatusCode == HttpStatusCode.TooManyRequests)
        .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));

static IAsyncPolicy<HttpResponseMessage> CreateCircuitBreakerPolicy()
    => HttpPolicyExtensions.HandleTransientHttpError()
        .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    await dbContext.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.UseCors("AllowAll");
    app.UseOpenApi();
    app.UseSwaggerUi(settings =>
    {
        settings.OAuth2Client = new OAuth2ClientSettings
        {
            ClientId = builder.Configuration["Keycloak:ClientId"],
            ClientSecret = builder.Configuration["Keycloak:ClientSecret"],
            UsePkceWithAuthorizationCodeGrant = false
        };
    });
}

app.UseRouting();
app.UseCustomLocalization();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");

app.MapControllers();

await app.UseOcelot();

app.Run();

static Uri? ResolveServiceUri(IConfiguration configuration, string serviceName)
{
    var servicesSection = configuration.GetSection("services").GetSection(serviceName);

    var directUri = servicesSection["uri"] ?? servicesSection["Uri"];
    if (Uri.TryCreate(directUri, UriKind.Absolute, out var parsed))
    {
        return parsed;
    }

    foreach (var child in servicesSection.GetChildren())
    {
        directUri = child["uri"] ?? child["Uri"];
        if (Uri.TryCreate(directUri, UriKind.Absolute, out parsed))
        {
            return parsed;
        }

        var host = child["host"] ?? child["Host"];
        var portValue = child["port"] ?? child["Port"];
        var scheme = child["scheme"] ?? child["Scheme"] ?? "http";

        if (!string.IsNullOrWhiteSpace(host) &&
            int.TryParse(portValue, out var port))
        {
            return new Uri($"{scheme}://{host}:{port}");
        }
    }

    return null;
}
