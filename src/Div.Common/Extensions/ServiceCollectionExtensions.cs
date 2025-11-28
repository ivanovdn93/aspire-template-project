using Div.Common.HealthChecks;
using Div.Common.Infrastructure;
using Div.Common.Localization;
using Div.Common.Services.DeadLetter;
using Div.Common.Services.Kafka;
using Div.Common.Services.Outbox;
using Div.Common.Settings;
using Div.Common.Settings.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Div.Common.Extensions;

/// <summary>
/// Extension methods for registering Common services in DI container.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers all Common services including Outbox pattern, Kafka, localization, and resilience.
    /// </summary>
    /// <typeparam name="TContext">DbContext type that implements IOutboxDbContext.</typeparam>
    /// <param name="services">Service collection.</param>
    /// <param name="configuration">Configuration instance.</param>
    /// <returns>Service collection for chaining.</returns>
    public static IServiceCollection AddCommon<TContext>(
        this IServiceCollection services,
        IConfiguration configuration)
        where TContext : DbContext, IOutboxDbContext
    {
        // expose the concrete DbContext as the base type so UnitOfWork resolves the same scoped instance
        services.AddScoped<DbContext>(sp => sp.GetRequiredService<TContext>());

        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<IOutboxDbContext>(sp => sp.GetRequiredService<TContext>());
        services.AddScoped<IOutboxService, OutboxService<TContext>>();
        services.AddScoped<IDeadLetterService, DeadLetterService>();
        services.AddHostedService<OutboxProcessorService>();

        services.AddSingleton<IEventProducer, KafkaEventProducer>();

        services.AddCustomLocalization();

        services.AddOptions<KafkaSettings>()
            .Bind(configuration.GetSection("KafkaSettings"))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<KafkaSettings>, KafkaSettingsValidator>();
        services.AddSingleton<IValidateOptions<KafkaProducerSettings>, KafkaProducerSettingsValidator>();
        services.AddSingleton<IValidateOptions<KafkaConsumerSettings>, KafkaConsumerSettingsValidator>();

        services.AddOptions<OutboxSettings>()
            .Bind(configuration.GetSection("OutboxSettings"))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<OutboxSettings>, OutboxSettingsValidator>();

        services.AddOptions<ResilienceSettings>()
            .Bind(configuration.GetSection("ResilienceSettings"))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<ResilienceSettings>, ResilienceSettingsValidator>();

        services.AddOptions<DiagnosticSettings>()
            .Bind(configuration.GetSection("DiagnosticSettings"))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }

    /// <summary>
    /// Registers only infrastructure services (DateTimeProvider, UnitOfWork) without Outbox/Kafka.
    /// Useful for services that don't need messaging capabilities.
    /// </summary>
    public static IServiceCollection AddCustomInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }

    /// <summary>
    /// Registers only Outbox pattern services without Kafka producer.
    /// Useful when you want to use outbox but have a different event publishing mechanism.
    /// </summary>
    public static IServiceCollection AddCustomOutbox<TContext>(
        this IServiceCollection services,
        IConfiguration configuration)
        where TContext : DbContext, IOutboxDbContext
    {
        services.AddScoped<IOutboxDbContext>(sp => sp.GetRequiredService<TContext>());
        services.AddScoped<IOutboxService, OutboxService<TContext>>();
        services.AddScoped<IDeadLetterService, DeadLetterService>();
        services.AddHostedService<OutboxProcessorService>();

        services.AddOptions<OutboxSettings>()
            .Bind(configuration.GetSection("OutboxSettings"))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<OutboxSettings>, OutboxSettingsValidator>();

        services.AddOptions<ResilienceSettings>()
            .Bind(configuration.GetSection("ResilienceSettings"))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<ResilienceSettings>, ResilienceSettingsValidator>();

        return services;
    }

    /// <summary>
    /// Registers Common health checks for Outbox and Kafka monitoring.
    /// Health checks are essential for production readiness and observability.
    /// </summary>
    /// <typeparam name="TContext">DbContext type that implements IOutboxDbContext.</typeparam>
    /// <param name="services">Service collection.</param>
    /// <param name="configuration">Configuration instance.</param>
    /// <returns>IHealthChecksBuilder for additional health check configuration.</returns>
    public static IHealthChecksBuilder AddCustomHealthChecks<TContext>(
        this IServiceCollection services,
        IConfiguration configuration)
        where TContext : DbContext, IOutboxDbContext
    {
        services.AddOptions<DiagnosticSettings>()
            .Bind(configuration.GetSection("DiagnosticSettings"))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var healthChecksBuilder = services.AddHealthChecks();

        var diagnosticSettings = configuration.GetSection("DiagnosticSettings").Get<DiagnosticSettings>() ?? new DiagnosticSettings();

        if (diagnosticSettings.HealthChecks.EnableOutboxCheck)
        {
            healthChecksBuilder.AddCheck<OutboxHealthCheck>(
                name: "outbox",
                failureStatus: HealthStatus.Unhealthy,
                tags: new[] { "outbox", "database", "ready" });
        }

        if (diagnosticSettings.HealthChecks.EnableKafkaCheck)
        {
            healthChecksBuilder.AddCheck<KafkaHealthCheck>(
                name: "kafka",
                failureStatus: HealthStatus.Unhealthy,
                tags: new[] { "kafka", "messaging", "ready" });
        }

        healthChecksBuilder.AddDbContextCheck<TContext>(
            name: "database",
            failureStatus: HealthStatus.Unhealthy,
            tags: new[] { "database", "ready" });

        return healthChecksBuilder;
    }
}
