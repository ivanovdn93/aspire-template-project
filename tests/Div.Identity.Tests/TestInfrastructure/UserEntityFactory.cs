using System.Reflection;
using Div.Identity.Domain.Entities;

namespace Div.Identity.Tests.TestInfrastructure;

internal static class UserEntityFactory
{
    public static UserEntity Create(string id, string email, bool enabled = true, bool emailVerified = true)
    {
        var user = Activator.CreateInstance<UserEntity>()!;
        SetProperty(user, nameof(UserEntity.Id), id);
        SetProperty(user, nameof(UserEntity.Email), email);
        SetProperty(user, nameof(UserEntity.Enabled), enabled);
        user.EmailVerified = emailVerified;
        return user;
    }

    public static UserEntity WithEmail(string email, bool enabled = true, bool emailVerified = true)
        => Create(Guid.NewGuid().ToString(), email, enabled, emailVerified);

    private static void SetProperty<T>(UserEntity user, string propertyName, T value)
    {
        typeof(UserEntity)
            .GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(user, value);
    }
}
