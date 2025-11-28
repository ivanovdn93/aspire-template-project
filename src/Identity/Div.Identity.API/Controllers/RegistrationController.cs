using Div.Common.Models.Responses;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Models.Responses;
using Div.Identity.Application.Services.Keycloak;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Div.Identity.API.Controllers;

[ApiController]
[AllowAnonymous]
[Route("[controller]")]
public sealed class RegistrationController(IKeycloakService keycloakService) : ControllerBase
{
    /// <summary>
    /// Registers a new user in the system
    /// </summary>
    /// <param name="request">User registration data</param>
    /// <returns>Newly registered user information</returns>
    /// <response code="201">Returns the newly created user</response>
    /// <response code="400">Registration data is invalid or user already exists</response>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(UserResponse))]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ErrorResponse))]
    public async Task<IActionResult> RegisterUser(RegisterUserRequest request)
    {
        var response = await keycloakService.RegisterUserAsync(request);
        
        if (!response.Success)
        {
            return BadRequest(response.Error);
        }
        
        return CreatedAtAction(
            nameof(UserController.GetUser), 
            "User", 
            new { id = response.Data!.Id }, 
            response.Data);
    }

    /// <summary>
    /// Sends a verification code to confirm user registration
    /// </summary>
    /// <param name="request">User data required to send the verification code</param>
    /// <returns>Result of sending the verification code</returns>
    /// <response code="200">Verification code successfully sent</response>
    /// <response code="400">Verification code could not be sent</response>
    [HttpPost("verification-code")]
    [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(UserResponse))]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ErrorResponse))]
    public async Task<IActionResult> SendRegisterVerificationCode(RegisterVerificationModelRequest request)
    {
        var response = await keycloakService.SendVerificationCodeAsync(request);

        if (!response.Success)
        {
            return BadRequest(response.Error);
        }

        return Ok();
    }

}
