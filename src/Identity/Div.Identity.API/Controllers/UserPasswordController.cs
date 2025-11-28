using Div.Common.Models.Responses;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Services.UserPasswordService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Div.Identity.API.Controllers;

[ApiController]
[AllowAnonymous]
[Route("[controller]")]
public sealed class UserPasswordController(IUserPasswordService userPasswordService) : ControllerBase
{
    /// <summary>
    /// Initiates password reset process for a user.
    /// Sends a password reset link to the specified email address.
    /// </summary>
    /// <param name="request">Request containing user's email address</param>
    /// <param name="ct">Operation cancellation token</param>
    /// <returns>
    /// Returns 204 No Content on successful password reset link delivery.
    /// Returns 400 Bad Request with error description on failure.
    /// </returns>
    [HttpPost("start-reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ErrorResponse))]
    public async Task<IActionResult> SendResetLink(StartResetUserPasswordRequest request,
        CancellationToken ct = default)
    {
        var response = await userPasswordService.StartResettingPassword(request, ct);

        if (!response.Success)
        {
            return BadRequest(response.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Performs user password reset using a reset token.
    /// Sets a new password for the user after token verification.
    /// </summary>
    /// <param name="token">Password reset token obtained from the email link</param>
    /// <param name="body">Request body containing the new password</param>
    /// <param name="ct">Operation cancellation token</param>
    /// <returns>
    /// Returns 204 No Content on successful password reset.
    /// Returns 400 Bad Request with error description on failure (invalid token, weak password, etc.).
    /// </returns>
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ErrorResponse))]
    public async Task<IActionResult> ResetPassword([FromQuery] string token, [FromBody] ResetPasswordRequest body,
        CancellationToken ct = default)
    {
        var resetRequest = new ResetUserPasswordRequest(token, body.NewPassword);

        var response = await userPasswordService.ResetPassword(resetRequest, ct);

        if (!response.Success)
        {
            return BadRequest(response.Error);
        }

        return NoContent();
    }

    public record ResetPasswordRequest(string NewPassword);
}