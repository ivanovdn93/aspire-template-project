using System.ComponentModel.DataAnnotations;

namespace Div.Common.Models;

/// <summary>
/// Defines the available user roles in the system.
/// </summary>
public enum UserRole
{
    /// <summary>
    /// Administrator role with full system access.
    /// </summary>
    [Display(Name = "Administrator")]
    Admin,

    /// <summary>
    /// Manager role for elevated business users.
    /// </summary>
    [Display(Name = "Manager")]
    Manager,

    /// <summary>
    /// Regular user role for standard access.
    /// </summary>
    [Display(Name = "User")]
    User
}

/// <summary>
/// Provides constants and parameters related to user roles.
/// </summary>
public static class UserParams
{
    /// <summary>
    /// List of user role names as defined in Keycloak identity provider.
    /// </summary>
    public static readonly string[] ListUserRolesKeyCloak =
    [
        "admin",
        "manager",
        "user"
    ];
}
