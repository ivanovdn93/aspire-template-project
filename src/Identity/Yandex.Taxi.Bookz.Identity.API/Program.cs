using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Yandex.Taxi.Bookz.Common.Auth;
using Yandex.Taxi.Bookz.Common.Infrastructure;
using Yandex.Taxi.Bookz.Identity.API.Services;
using Yandex.Taxi.Bookz.Identity.Domain.Entities;
using Yandex.Taxi.Bookz.Identity.Domain.Interfaces;
using Yandex.Taxi.Bookz.Identity.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddDbContext<IdentityDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("identitydb")));

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
builder.Services.AddSingleton(jwt);

builder.Services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
builder.Services.AddSingleton<IPasswordHasher<UserEntity>, PasswordHasher<UserEntity>>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<TokenService>();

builder.Services.AddControllers();
builder.Services.AddOpenApiDocument(config => config.Title = "Yandex.Taxi.Bookz — Identity API");

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseOpenApi();
    app.UseSwaggerUi();
}

app.MapControllers();
app.MapDefaultEndpoints();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.Run();
