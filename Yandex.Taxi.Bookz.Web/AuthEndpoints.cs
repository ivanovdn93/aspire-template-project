using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Yandex.Taxi.Bookz.Web.Services;

namespace Yandex.Taxi.Bookz.Web;

/// <summary>
/// Server-side endpoints that need the raw <see cref="HttpContext"/>: sign-in/out (to write the
/// auth cookie) and a download proxy (to stream a book from the Books API using the user's token).
/// </summary>
public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/auth/register", async (HttpContext ctx, IdentityApiClient identity) =>
        {
            var form = await ctx.Request.ReadFormAsync();
            var (auth, error) = await identity.RegisterAsync(
                form["email"].ToString(), form["password"].ToString(), form["displayName"].ToString(), ctx.RequestAborted);

            if (auth is null)
            {
                return Results.Redirect($"/register?error={Uri.EscapeDataString(error ?? "auth.error")}");
            }

            await SignInAsync(ctx, auth);
            return Results.Redirect("/library");
        }).DisableAntiforgery();

        app.MapPost("/auth/login", async (HttpContext ctx, IdentityApiClient identity) =>
        {
            var form = await ctx.Request.ReadFormAsync();
            var (auth, error) = await identity.LoginAsync(
                form["email"].ToString(), form["password"].ToString(), ctx.RequestAborted);

            if (auth is null)
            {
                return Results.Redirect($"/login?error={Uri.EscapeDataString(error ?? "auth.error")}");
            }

            await SignInAsync(ctx, auth);
            return Results.Redirect("/library");
        }).DisableAntiforgery();

        app.MapPost("/auth/logout", async (HttpContext ctx) =>
        {
            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect("/login");
        }).DisableAntiforgery();

        // Download proxy: streams the file from the Books API to the browser using the user's JWT.
        app.MapGet("/books/{id:guid}/download", async (Guid id, HttpContext ctx, BooksApiClient books) =>
        {
            var token = ctx.User.FindFirst("access_token")?.Value;
            if (string.IsNullOrEmpty(token))
            {
                return Results.Unauthorized();
            }

            var (stream, contentType, fileName) = await books.DownloadAsync(id, token, ctx.RequestAborted);
            return stream is null
                ? Results.NotFound()
                : Results.File(stream, contentType, fileName);
        }).RequireAuthorization();
    }

    private static async Task SignInAsync(HttpContext ctx, AuthResponseDto auth)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, auth.UserId),
            new(ClaimTypes.Name, auth.DisplayName),
            new(ClaimTypes.Email, auth.Email),
            new(ClaimTypes.Role, auth.Role),
            new("access_token", auth.Token)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await ctx.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true, ExpiresUtc = auth.ExpiresAtUtc });
    }
}
