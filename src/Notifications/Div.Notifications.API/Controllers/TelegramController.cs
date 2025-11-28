using Div.Common.Models.Responses;
using Div.Notifications.Application.Services;
using Div.Notifications.Application.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Div.Notifications.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public sealed class TelegramController(ITelegramService telegramService) : ControllerBase
{
    /// <summary>
    /// Generates a Telegram Deep Link for user linking
    /// </summary>
    /// <param name="userId">User ID for linking</param>
    /// <param name="cancellationToken"></param>
    /// <returns>Deep Link and verification token</returns>
    /// <response code="200">Returns the Telegram Deep Link</response>
    /// <response code="400">Invalid request data</response>
    [HttpPost("generate-link/{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(TelegramLinkResponse))]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ErrorResponse))]
    public async Task<IActionResult> GenerateTelegramLink(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!User.IsInRole("admin"))
        {
            var requesterId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(requesterId, out var requesterGuid) || requesterGuid != userId)
            {
                return Forbid();
            }
        }

        var response = await telegramService.GenerateTelegramLinkAsync(userId, cancellationToken);

        if (!response.Success)
        {
            return BadRequest(response.Error);
        }

        return Ok(response.Data);
    }
}
