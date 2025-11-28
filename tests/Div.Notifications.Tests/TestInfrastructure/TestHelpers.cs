using Div.Notifications.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Div.Notifications.Tests.TestInfrastructure;

internal static class TestHelpers
{
    public static NotificationDbContext CreateInMemoryContext(string? databaseName = null)
    {
        var options = new DbContextOptionsBuilder<NotificationDbContext>()
            .UseInMemoryDatabase(databaseName ?? Guid.NewGuid().ToString())
            .Options;

        var context = new NotificationDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }
}
