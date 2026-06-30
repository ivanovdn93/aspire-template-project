using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Yandex.Taxi.Bookz.Books.Application.Services;
using Yandex.Taxi.Bookz.Books.Domain.Interfaces;
using Yandex.Taxi.Bookz.Books.Infrastructure.Data;
using Yandex.Taxi.Bookz.Books.Infrastructure.Storage;
using Yandex.Taxi.Bookz.Common.Auth;
using Yandex.Taxi.Bookz.Common.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Database (connection string "booksdb" is injected by the Aspire AppHost, or read from appsettings when run standalone).
builder.Services.AddDbContext<BooksDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("booksdb")));

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();

builder.Services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
builder.Services.AddScoped<IBookRepository, BookRepository>();
builder.Services.AddScoped<BookService>();

// Book files are stored on local disk behind the IBookStorage abstraction (swappable for S3/MinIO).
var storageRoot = builder.Configuration["BookStorage:RootPath"];
if (string.IsNullOrWhiteSpace(storageRoot))
{
    storageRoot = Path.Combine(builder.Environment.ContentRootPath, "book-storage");
}

builder.Services.AddScoped<IBookStorage>(sp =>
    new LocalFileBookStorage(storageRoot, sp.GetRequiredService<ILogger<LocalFileBookStorage>>()));

// Allow large book uploads (up to ~200 MB).
const long maxUpload = 210_000_000;
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = maxUpload);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxUpload);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey)),
            ValidateLifetime = true,
            NameClaimType = "sub",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddOpenApiDocument(config => config.Title = "Yandex.Taxi.Bookz — Books API");

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseOpenApi();
    app.UseSwaggerUi();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapDefaultEndpoints();

// Create the schema on startup (no EF migrations needed for this project).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BooksDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.Run();
