using Div.Notifications.Application.Services;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Domain.Repositories;
using Div.Notifications.Infrastructure.Data;
using Div.Notifications.Infrastructure.Repositories;
using Div.Notifications.Infrastructure.Senders;
using Div.Notifications.Infrastructure.Settings;
using Div.Notifications.Worker.BackgroundServices;
using Microsoft.EntityFrameworkCore;
using Div.Common.Infrastructure;
using Div.Notifications.Application.Settings;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

builder.Services.Configure<KafkaSettings>(builder.Configuration.GetSection("Kafka"));
builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("Smtp"));
builder.Services.Configure<TelegramSettings>(builder.Configuration.GetSection("Telegram"));
builder.Services.AddOptions<NotificationProcessingSettings>()
    .Bind(builder.Configuration.GetSection("NotificationProcessing"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<SmtpSettings>()
    .Bind(builder.Configuration.GetSection("Smtp"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<TelegramSettings>()
    .Bind(builder.Configuration.GetSection("Telegram"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<KafkaSettings>()
    .Bind(builder.Configuration.GetSection("Kafka"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddDbContext<NotificationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("NotificationsDb")));

builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<ITelegramUserRepository, TelegramUserRepository>();

builder.Services.AddScoped<TelegramBotApiService>();
builder.Services.AddScoped<ITelegramService, TelegramService>();
builder.Services.AddScoped<IDateTimeProvider, DateTimeProvider>();

builder.Services.AddSingleton<INotificationSender, EmailNotificationSender>();
builder.Services.AddSingleton<INotificationSender, TelegramNotificationSender>();

builder.Services.AddScoped<INotificationService, NotificationService>();

builder.Services.AddEventConsumers();

builder.Services.AddHostedService<NotificationProcessingService>();
builder.Services.AddHostedService<KafkaConsumerService>();
builder.Services.AddHostedService<TelegramBotBackgroundService>();
builder.Services.AddHttpClient();

var host = builder.Build();

using (var scope = host.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
    db.Database.Migrate();
}

host.Run();
