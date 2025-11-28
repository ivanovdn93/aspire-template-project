using System.ComponentModel.DataAnnotations;

namespace Div.Identity.Application.Settings;

public sealed record KeycloakSettings
{
    [Required]
    [Url]
    public string OpenIdUrl { get; init; } = string.Empty;

    [Required]
    [Url]
    public string AdminBaseUrl { get; init; } = string.Empty;

    [Required]
    public string Realm { get; init; } = string.Empty;

    [Required]
    public string ClientId { get; init; } = string.Empty;

    [Required]
    public string ClientSecret { get; init; } = string.Empty;

    [Required]
    [Url]
    public string AuthUrl { get; init; } = string.Empty;

    [Required]
    [Url]
    public string TokenUrl { get; init; } = string.Empty;

    [Required]
    public string Authority { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    public string RolesSource { get; init; } = "Realm";

    [Required]
    public string Resource { get; init; } = string.Empty;
}
