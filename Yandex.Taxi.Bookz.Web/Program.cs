using Microsoft.AspNetCore.Authentication.Cookies;
using Yandex.Taxi.Bookz.Web;
using Yandex.Taxi.Bookz.Web.Components;
using Yandex.Taxi.Bookz.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "yandex.taxi.bookz.auth";
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();

// Typed HTTP clients resolved via Aspire service discovery (resilience is added by AddServiceDefaults).
builder.Services.AddHttpClient<IdentityApiClient>(client =>
    client.BaseAddress = new Uri("http://identity-api"));
builder.Services.AddHttpClient<BooksApiClient>(client =>
    client.BaseAddress = new Uri("http://books-api"));

var app = builder.Build();

app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapDefaultEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.MapAuthEndpoints();

app.Run();
