using Div.Common.Localization;
using Div.Common.Models.Responses;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Services.Throttling;
using Div.Identity.Application.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Identity.Application.Services.UserPasswordService;

public sealed class UserPasswordServiceCacheDecorator(
    IUserPasswordService userPasswordService,
    IOptions<JwtOptions> jwtOptions,
    IThrottleStore throttleStore,
    ILogger<UserPasswordServiceCacheDecorator> logger)
    : IUserPasswordService
{
    private readonly JwtOptions _jwtOptions = jwtOptions.Value;

    public async Task<ApiResponse> StartResettingPassword(StartResetUserPasswordRequest request,
        CancellationToken ct = default)
    {
        var isMultipleAttempt = await IsBlockedAsync($"email{request.Email}", ct);
        if (isMultipleAttempt)
        {
            return ApiResponse.Fail(new ErrorResponse(ErrorCodes.MultipleAttemptsToSendResetPasswordEmail));
        }
        
        var response = await userPasswordService.StartResettingPassword(request, ct);

        if (response.Success)
        {
            await BlockAsync($"email{request.Email}", ct);
        }
        
        return response;
    }

    public async Task<ApiResponse> ResetPassword(ResetUserPasswordRequest request, CancellationToken ct = default)
    {
        var isMultipleAttempt = await IsBlockedAsync($"resettoken{request.ResetPasswordToken}", ct);
        if (isMultipleAttempt)
        {
            return ApiResponse.Fail(new ErrorResponse(ErrorCodes.MultipleAttemptsToUseToken));
        }
        
        var response = await userPasswordService.ResetPassword(request, ct);

        if (response.Success)
        {
            await BlockAsync($"resettoken{request.ResetPasswordToken}", ct);
        }
        
        return response;
    }

    private async Task<bool> IsBlockedAsync(string key, CancellationToken cancellationToken)
    {
        var blocked = await throttleStore.IsBlockedAsync(key, cancellationToken);

        if (blocked)
        {
            logger.LogWarning("Multiple attempts detected for key {key}", key);
        }

        return blocked;
    }

    private Task BlockAsync(string key, CancellationToken cancellationToken)
        => throttleStore.BlockAsync(key, TimeSpan.FromSeconds(_jwtOptions.ResetPasswordTokenExpiresInSeconds), cancellationToken);
}
