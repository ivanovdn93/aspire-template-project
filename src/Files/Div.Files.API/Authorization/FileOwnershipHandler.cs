using System.Security.Claims;
using Div.Files.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;

namespace Div.Files.API.Authorization;

public sealed class FileOwnershipHandler(IFileRepository fileRepository) : AuthorizationHandler<FileOwnershipRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        FileOwnershipRequirement requirement)
    {
        if (context.Resource is not HttpContext httpContext)
        {
            context.Fail();
            return;
        }

        if (!httpContext.Request.RouteValues.TryGetValue("id", out var fileIdValue) ||
            !Guid.TryParse(fileIdValue?.ToString(), out var fileId))
        {
            context.Fail();
            return;
        }

        var userIdClaim = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            context.Fail();
            return;
        }

        if (context.User.IsInRole("admin"))
        {
            context.Succeed(requirement);
            return;
        }

        var cancellationToken = httpContext.RequestAborted;
        var file = await fileRepository.GetByIdAsyncReadOnly(fileId, cancellationToken);
        if (file != null && file.UploadedBy == userId)
        {
            context.Succeed(requirement);
            return;
        }

        context.Fail();
    }
}
