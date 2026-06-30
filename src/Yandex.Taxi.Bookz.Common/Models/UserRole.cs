namespace Yandex.Taxi.Bookz.Common.Models;

/// <summary>
/// Roles available to users of the Yandex.Taxi.Bookz library.
/// </summary>
public static class UserRoles
{
    public const string Admin = "admin";
    public const string User = "user";

    public static readonly string[] All = [Admin, User];
}
