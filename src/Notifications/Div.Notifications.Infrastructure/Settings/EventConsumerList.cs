using Div.Notifications.Infrastructure.Consumers;
using Microsoft.Extensions.DependencyInjection;

namespace Div.Notifications.Infrastructure.Settings;

public static class EventConsumerList
{
    public static readonly List<Type> EventConsumerTypes =
    [
        typeof(UserRegisteredEventConsumer),
        typeof(SendEmailVerificationEventConsumer),
        typeof(UserResetPasswordStartedEventConsumer)
    ];
}

public static class ServiceCollectionExtensions
{
    public static void AddEventConsumers(this IServiceCollection services)
    {
        services.AddScoped<UserResetPasswordStartedEventConsumer>();
        services.AddScoped<UserRegisteredEventConsumer>();
        services.AddScoped<SendEmailVerificationEventConsumer>();
    }
}