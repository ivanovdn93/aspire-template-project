using System.Text;
using System.Text.Json;
using Div.Common.Localization;
using Div.Common.Models.Responses;
using Div.Common.Services.Outbox;
using Div.Common.Settings;
using Div.Identity.Application.Abstractions.Security;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Services.Keycloak;
using Div.Identity.Application.Settings;
using Div.Identity.Domain.Repositories;
using Div.Notifications.Domain.Events;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Identity.Application.Services.UserPasswordService;

public sealed class UserPasswordService(
    IJwtProvider jwtProvider,
    IUserRepository userRepository,
    IOutboxService outboxService,
    IKeycloakAdminClient keycloakAdminClient,
    IOptions<KeycloakSettings> options,
    IOptions<KafkaSettings> kafkaOptions,
    IOptions<ResetPasswordUrlOptions> urlOptions,
    ILogger<UserPasswordService> logger) : IUserPasswordService
{
    private readonly KeycloakSettings _options = options.Value;
    private readonly ResetPasswordUrlOptions _urlOptions = urlOptions.Value;
    private readonly KafkaSettings _kafkaSettings = kafkaOptions.Value;

    public async Task<ApiResponse> StartResettingPassword(StartResetUserPasswordRequest request,
        CancellationToken ct = default)
    {
        return await ExecuteWithErrorHandling(async () =>
            {
                var user = await userRepository.GetUserByEmail(request.Email);
                if (user == null)
                {
                    logger.LogWarning("User with email {email} not found for resetting password", request.Email);
                    return ApiResponse.Ok();
                }

                if (!user.IsCanChangePassword())
                {
                    return ApiResponse.Fail(new ErrorResponse(ErrorCodes.PasswordCannotBeChanged));
                }

                var resetToken = jwtProvider.GenerateResetPasswordToken(user);
                var url = $"{_urlOptions.Url}?token={resetToken}";

                await outboxService.AddMessageAsync(
                    GetTopicName(_kafkaSettings.Topics.UserResetPasswordStarted),
                    new UserResetPasswordStartedEvent(request.Email, url), ct);

                return ApiResponse.Ok();
            },
            errorCode: ErrorCodes.ResettingPasswordFailed,
            (log, ex) => log.LogError(ex, "Failed to start resetting password for user with email {email}",
                request.Email));
    }

    public async Task<ApiResponse> ResetPassword(ResetUserPasswordRequest request, CancellationToken ct = default)
    {
        var verifyingResult = await jwtProvider.VerifyResetPasswordTokenAndGetClaims(request.ResetPasswordToken);
        if (!verifyingResult.IsVerified)
        {
            return ApiResponse.Fail(new ErrorResponse(ErrorCodes.InvalidToken));
        }

        var emailClaim = verifyingResult.Claims?.FirstOrDefault(c => c.Type == "email");
        var email = emailClaim?.Value;
        if (string.IsNullOrWhiteSpace(email))
        {
            logger.LogCritical("Email claim is missing in a verified reset password token");
            return ApiResponse.Fail(new ErrorResponse(ErrorCodes.InvalidToken));
        }

        return await ExecuteWithErrorHandling(async () =>
            {
                var user = await userRepository.GetUserByEmail(email);
                if (user == null)
                {
                    return ApiResponse.Fail(new ErrorResponse(ErrorCodes.UserNotFound));
                }

                if (!user.IsCanChangePassword())
                {
                    return ApiResponse.Fail(new ErrorResponse(ErrorCodes.PasswordCannotBeChanged));
                }
                
                await ResetUserPasswordInKeycloak(user.Id, request.NewPassword, ct);

                return ApiResponse.Ok();
            },
            errorCode: ErrorCodes.ResetPasswordFailed,
            (log, ex) => log.LogError(ex, "Failed to reset password for user with email: {email}", email));
    }

    private async Task ResetUserPasswordInKeycloak(string userId,
        string newPassword,
        CancellationToken ct = default)
    {
        var newCredentials = new
        {
            type = "password",
            value = newPassword,
            temporary = false
        };

        var updateData = new Dictionary<string, object>
        {
            ["type"] = newCredentials.type,
            ["value"] = newCredentials.value,
            ["temporary"] = newCredentials.temporary
        };

        using var content = new StringContent(
            JsonSerializer.Serialize(updateData),
            Encoding.UTF8,
            "application/json");

        using var response = await keycloakAdminClient.PutAsync(
            $"/admin/realms/{_options.Realm}/users/{userId}/reset-password",
            content, ct);

        response.EnsureSuccessStatusCode();
    }

    private async Task<ApiResponse> ExecuteWithErrorHandling(
        Func<Task<ApiResponse>> func,
        string errorCode,
        Action<ILogger, Exception> logging)
    {
        try
        {
            return await func.Invoke();
        }
        catch (Exception e)
        {
            logging(logger, e);
            return ApiResponse.Fail(new ErrorResponse(errorCode));
        }
    }

    private string GetTopicName(string topicName)
        => _kafkaSettings.Topics.GetFullTopicName(topicName);
}
