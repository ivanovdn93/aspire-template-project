using Div.Common.Models;
using Div.Common.Models.Responses;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Div.Identity.Application.Services.Keycloak;
using Microsoft.AspNetCore.Mvc;

namespace Div.Identity.API.Controllers;

[ApiController]
[Route("[controller]")]
[Authorize(Policy = nameof(UserRole.Admin))]
public sealed class UserController(IKeycloakService keycloakService) : ControllerBase
{
    /// <summary>
    /// Creates a new user in the system
    /// </summary>
    /// <param name="request">User creation data</param>
    /// <returns>Created user information</returns>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(UserResponse))]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ErrorResponse))]
    public async Task<IActionResult> CreateUser(CreateUserRequest request)
    {
        var response = await keycloakService.CreateUserAsync(request);
        
        if (!response.Success)
        {
            return BadRequest(response.Error);
        }
        
        return CreatedAtAction(nameof(GetUser), new { id = response.Data!.Id }, response.Data);
    }

    /// <summary>
    /// Retrieves user information by user ID
    /// </summary>
    /// <param name="id">User identifier</param>
    /// <returns>User details</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserResponse))]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ErrorResponse))]
    public async Task<IActionResult> GetUser(string id)
    {
        var response = await keycloakService.GetUserAsync(id);
        
        if (!response.Success)
        {
            return BadRequest(response.Error);
        }
        
        return Ok(response.Data);
    }

    /// <summary>
    /// Updates user information
    /// </summary>
    /// <param name="id">User identifier to update</param>
    /// <param name="request">Updated user data</param>
    /// <returns>No content if successful</returns>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ErrorResponse))]
    public async Task<IActionResult> UpdateUser(string id, UpdateUserRequest request)
    {
        var response = await keycloakService.UpdateUserAsync(id, request);
        
        if (!response.Success)
        {
            return BadRequest(response.Error);
        }
        
        return NoContent();
    }
    
    
    /// <summary>
    /// Deletes a user from the system
    /// </summary>
    /// <param name="id">User identifier to delete</param>
    /// <returns>No content if successful</returns>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ErrorResponse))]
    public async Task<IActionResult> DeleteUser(string id)
    {
        var response = await keycloakService.DeleteUserAsync(id);
        
        if (!response.Success)
        {
            return BadRequest(response.Error);
        }
        
        return NoContent();
    }

    /// <summary>
    /// Assigns a role to a user
    /// </summary>
    /// <param name="id">User identifier</param>
    /// <param name="role">Role name to assign</param>
    /// <returns>No content if successful</returns>
    [HttpPost("{id}/roles/{role}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ErrorResponse))]
    public async Task<IActionResult> AssignRole(string id, string role)
    {
        var response = await keycloakService.AssignRoleAsync(id, role);
        
        if (!response.Success)
        {
            return BadRequest(response.Error);
        }
        
        return NoContent();
    }
}