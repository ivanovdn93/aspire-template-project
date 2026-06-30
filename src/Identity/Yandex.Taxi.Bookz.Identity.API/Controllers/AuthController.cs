using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Yandex.Taxi.Bookz.Common.Infrastructure;
using Yandex.Taxi.Bookz.Common.Models;
using Yandex.Taxi.Bookz.Common.Models.Responses;
using Yandex.Taxi.Bookz.Identity.API.Models;
using Yandex.Taxi.Bookz.Identity.API.Services;
using Yandex.Taxi.Bookz.Identity.Domain.Entities;
using Yandex.Taxi.Bookz.Identity.Domain.Interfaces;

namespace Yandex.Taxi.Bookz.Identity.API.Controllers;

/// <summary>
/// Registration and login. Both endpoints return a JWT the web frontend stores and forwards to the Books API.
/// </summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    IUserRepository userRepository,
    IPasswordHasher<UserEntity> passwordHasher,
    TokenService tokenService,
    IDateTimeProvider dateTimeProvider) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(ApiResponse<AuthResponse>.Fail(new ErrorResponse(AuthErrorCodes.InvalidRequest)));
        }

        var email = NormalizeEmail(request.Email);
        if (await userRepository.ExistsByEmailAsync(email, cancellationToken))
        {
            return Conflict(ApiResponse<AuthResponse>.Fail(new ErrorResponse(AuthErrorCodes.EmailTaken)));
        }

        var user = new UserEntity
        {
            Id = Guid.NewGuid(),
            Email = email,
            DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? email : request.DisplayName.Trim(),
            Role = UserRoles.User,
            CreatedAt = dateTimeProvider.UtcNowOffset,
            PasswordHash = string.Empty
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        await userRepository.AddAsync(user, cancellationToken);

        return Ok(ApiResponse<AuthResponse>.Ok(BuildAuthResponse(user)));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(ApiResponse<AuthResponse>.Fail(new ErrorResponse(AuthErrorCodes.InvalidRequest)));
        }

        var email = NormalizeEmail(request.Email);
        var user = await userRepository.GetByEmailAsync(email, cancellationToken);
        if (user is null)
        {
            return Unauthorized(ApiResponse<AuthResponse>.Fail(new ErrorResponse(AuthErrorCodes.InvalidCredentials)));
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return Unauthorized(ApiResponse<AuthResponse>.Fail(new ErrorResponse(AuthErrorCodes.InvalidCredentials)));
        }

        return Ok(ApiResponse<AuthResponse>.Ok(BuildAuthResponse(user)));
    }

    private AuthResponse BuildAuthResponse(UserEntity user)
    {
        var (token, expiresAt) = tokenService.CreateToken(user);
        return new AuthResponse(token, expiresAt, user.Id.ToString(), user.Email, user.DisplayName, user.Role);
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
