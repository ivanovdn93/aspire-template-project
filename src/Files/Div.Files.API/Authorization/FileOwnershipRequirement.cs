using Microsoft.AspNetCore.Authorization;

namespace Div.Files.API.Authorization;

public sealed class FileOwnershipRequirement : IAuthorizationRequirement
{
}