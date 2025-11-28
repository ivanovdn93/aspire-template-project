using Div.Common.Localization;
using Div.Common.Models.Responses;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Services.Throttling;
using Div.Identity.Application.Services.UserPasswordService;
using Div.Identity.Application.Settings;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Div.Identity.Tests.UnitTests;

public class UserPasswordServiceCacheDecoratorTests
{
    private readonly IUserPasswordService _innerService = Substitute.For<IUserPasswordService>();
    private readonly IThrottleStore _throttleStore = Substitute.For<IThrottleStore>();
    private readonly UserPasswordServiceCacheDecorator _decorator;

    public UserPasswordServiceCacheDecoratorTests()
    {
        var options = Options.Create(new JwtOptions
        {
            SecretKey = new string('k', 32),
            Issuer = "issuer",
            ResetPasswordTokenExpiresInSeconds = 600
        });

        var logger = Substitute.For<ILogger<UserPasswordServiceCacheDecorator>>();
        _decorator = new UserPasswordServiceCacheDecorator(_innerService, options, _throttleStore, logger);
    }

    [Fact]
    public async Task StartResettingPassword_WhenBlocked_ShouldShortCircuitWithError()
    {
        const string email = "user@example.com";
        _throttleStore.IsBlockedAsync($"email{email}", Arg.Any<CancellationToken>()).Returns(true);

        var response = await _decorator.StartResettingPassword(new StartResetUserPasswordRequest(email));

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.MultipleAttemptsToSendResetPasswordEmail);
        await _innerService.DidNotReceiveWithAnyArgs().StartResettingPassword(default!, default);
    }

    [Fact]
    public async Task ResetPassword_WhenBlocked_ShouldShortCircuitWithError()
    {
        const string token = "reset-token";
        _throttleStore.IsBlockedAsync($"resettoken{token}", Arg.Any<CancellationToken>()).Returns(true);

        var response = await _decorator.ResetPassword(new ResetUserPasswordRequest(token, "new-password"));

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.MultipleAttemptsToUseToken);
        await _innerService.DidNotReceiveWithAnyArgs().ResetPassword(default!, default);
    }

    [Fact]
    public async Task ResetPassword_OnSuccess_ShouldBlockFurtherAttempts()
    {
        const string token = "reset-token";
        _throttleStore.IsBlockedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        _innerService.ResetPassword(Arg.Any<ResetUserPasswordRequest>(), Arg.Any<CancellationToken>())
            .Returns(ApiResponse.Ok());

        var response = await _decorator.ResetPassword(new ResetUserPasswordRequest(token, "new-password"));

        response.Success.Should().BeTrue();
        await _throttleStore.Received(1).BlockAsync(
            $"resettoken{token}",
            TimeSpan.FromSeconds(600),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StartResettingPassword_FailureShouldNotBlock()
    {
        const string email = "user@example.com";
        _throttleStore.IsBlockedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        _innerService.StartResettingPassword(Arg.Any<StartResetUserPasswordRequest>(), Arg.Any<CancellationToken>())
            .Returns(ApiResponse.Fail(new ErrorResponse(ErrorCodes.ResettingPasswordFailed)));

        var response = await _decorator.StartResettingPassword(new StartResetUserPasswordRequest(email));

        response.Success.Should().BeFalse();
        await _throttleStore.DidNotReceive().BlockAsync(
            Arg.Is<string>(key => key.StartsWith("email", StringComparison.Ordinal)),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());
    }
}
