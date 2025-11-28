using System.Net;
using System.Net.Http;
using System.Security.Claims;
using Div.Common.Localization;
using Div.Common.Models.Responses;
using Div.Common.Services.Outbox;
using Div.Common.Settings;
using Div.Identity.Application.Abstractions.Security;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Services.Keycloak;
using Div.Identity.Application.Services.UserPasswordService;
using Div.Identity.Application.Settings;
using Div.Identity.Domain.Entities;
using Div.Identity.Domain.Repositories;
using Div.Identity.Tests.TestInfrastructure;
using Div.Notifications.Domain.Events;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Div.Identity.Tests.UnitTests;

public class UserPasswordServiceTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IOutboxService _outboxService = Substitute.For<IOutboxService>();
    private readonly IKeycloakAdminClient _keycloakAdminClient = Substitute.For<IKeycloakAdminClient>();
    private readonly IJwtProvider _jwtProvider = Substitute.For<IJwtProvider>();
    private readonly UserPasswordService _service;

    public UserPasswordServiceTests()
    {
        var keycloakOptions = Options.Create(new KeycloakSettings
        {
            OpenIdUrl = "https://keycloak.test/auth",
            AdminBaseUrl = "https://keycloak.test/admin",
            Realm = "test-realm",
            ClientId = "client",
            ClientSecret = "secret",
            AuthUrl = "https://keycloak.test/auth",
            TokenUrl = "https://keycloak.test/token",
            Authority = "authority",
            Audience = "audience",
            Resource = "resource"
        });

        var kafkaOptions = Options.Create(new KafkaSettings
        {
            BootstrapServers = "localhost:9092",
            Topics = new KafkaTopics
            {
                TopicPrefix = "dev.",
                UserRegistered = "user-registered",
                SendVerificationCode = "verification",
                UserResetPasswordStarted = "reset-started",
                AppointmentCreated = "appointment-created",
                AppointmentCancelled = "appointment-cancelled"
            },
            Producer = new KafkaProducerSettings(),
            Consumer = new KafkaConsumerSettings { GroupId = "group" }
        });

        var resetPasswordUrlOptions = Options.Create(new ResetPasswordUrlOptions
        {
            Url = "https://frontend/reset"
        });

        var logger = Substitute.For<ILogger<UserPasswordService>>();
        _service = new UserPasswordService(
            _jwtProvider,
            _userRepository,
            _outboxService,
            _keycloakAdminClient,
            keycloakOptions,
            kafkaOptions,
            resetPasswordUrlOptions,
            logger);
    }

    [Fact]
    public async Task StartResettingPassword_ShouldReturnOk_WhenUserNotFound()
    {
        var email = "missing@example.com";
        _userRepository.GetUserByEmail(email).Returns((UserEntity?)null);

        var response = await _service.StartResettingPassword(new StartResetUserPasswordRequest(email));

        response.Success.Should().BeTrue();
        _jwtProvider.DidNotReceive().GenerateResetPasswordToken(Arg.Any<UserEntity>());
        await _outboxService.DidNotReceive().AddMessageAsync<UserResetPasswordStartedEvent>(
            Arg.Any<string>(),
            Arg.Any<UserResetPasswordStartedEvent>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StartResettingPassword_ShouldFail_WhenPasswordCannotBeChanged()
    {
        var email = "user@example.com";
        var user = UserEntityFactory.Create("user-id", email, enabled: false, emailVerified: false);
        _userRepository.GetUserByEmail(email).Returns(user);

        var response = await _service.StartResettingPassword(new StartResetUserPasswordRequest(email));

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.PasswordCannotBeChanged);
        await _outboxService.DidNotReceiveWithAnyArgs().AddMessageAsync<UserResetPasswordStartedEvent>(default!, default!, default);
    }

    [Fact]
    public async Task StartResettingPassword_ShouldPublishEvent_WhenUserIsEligible()
    {
        var email = "user@example.com";
        var user = UserEntityFactory.Create("user-id", email);
        _userRepository.GetUserByEmail(email).Returns(user);
        _jwtProvider.GenerateResetPasswordToken(user).Returns("jwt-token");
        _outboxService.AddMessageAsync(Arg.Any<string>(), Arg.Any<UserResetPasswordStartedEvent>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Guid.NewGuid()));

        var response = await _service.StartResettingPassword(new StartResetUserPasswordRequest(email));

        response.Success.Should().BeTrue();
        await _outboxService.Received(1).AddMessageAsync(
            "dev.reset-started",
            Arg.Is<UserResetPasswordStartedEvent>(e =>
                e.Email == email &&
                e.ResetPasswordLink.Contains("jwt-token", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResetPassword_ShouldReturnInvalidToken_WhenVerificationFails()
    {
        _jwtProvider.VerifyResetPasswordTokenAndGetClaims("bad-token")
            .Returns(new IJwtProvider.VerifyingResult(false));

        var response = await _service.ResetPassword(new ResetUserPasswordRequest("bad-token", "pwd"));

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.InvalidToken);
        await _userRepository.DidNotReceive().GetUserByEmail(Arg.Any<string>());
    }

    [Fact]
    public async Task ResetPassword_ShouldReturnUserNotFound_WhenEmailMissingInDatabase()
    {
        var email = "user@example.com";
        _jwtProvider.VerifyResetPasswordTokenAndGetClaims(Arg.Any<string>())
            .Returns(new IJwtProvider.VerifyingResult(true, [new Claim("email", email)]));
        _userRepository.GetUserByEmail(email).Returns((UserEntity?)null);

        var response = await _service.ResetPassword(new ResetUserPasswordRequest("token", "pwd"));

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.UserNotFound);
        await _keycloakAdminClient.DidNotReceiveWithAnyArgs().PutAsync(default!, default!, default);
    }

    [Fact]
    public async Task ResetPassword_ShouldReturnCannotChange_WhenUserIsNotEligible()
    {
        var email = "user@example.com";
        var user = UserEntityFactory.Create("kc-user-id", email, enabled: false, emailVerified: false);

        _jwtProvider.VerifyResetPasswordTokenAndGetClaims(Arg.Any<string>())
            .Returns(new IJwtProvider.VerifyingResult(true, [new Claim("email", email)]));
        _userRepository.GetUserByEmail(email).Returns(user);

        var response = await _service.ResetPassword(new ResetUserPasswordRequest("token", "newPassword1!"));

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.PasswordCannotBeChanged);
        await _keycloakAdminClient.DidNotReceiveWithAnyArgs().PutAsync(default!, default!, default);
    }

    [Fact]
    public async Task ResetPassword_ShouldUpdateKeycloak_WhenTokenValidAndUserExists()
    {
        var email = "user@example.com";
        var user = UserEntityFactory.Create("kc-user-id", email);

        _jwtProvider.VerifyResetPasswordTokenAndGetClaims(Arg.Any<string>())
            .Returns(new IJwtProvider.VerifyingResult(true, [new Claim("email", email)]));
        _userRepository.GetUserByEmail(email).Returns(user);
        string? sentPayload = null;
        _keycloakAdminClient.PutAsync(
                Arg.Any<string>(),
                Arg.Any<HttpContent>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent)))
            .AndDoes(call =>
            {
                var content = call.Arg<HttpContent>();
                sentPayload = content.ReadAsStringAsync().GetAwaiter().GetResult();
            });

        var response = await _service.ResetPassword(new ResetUserPasswordRequest("token", "newPassword1!"));

        response.Success.Should().BeTrue();
        await _keycloakAdminClient.Received(1).PutAsync(
            "/admin/realms/test-realm/users/kc-user-id/reset-password",
            Arg.Any<HttpContent>(),
            Arg.Any<CancellationToken>());
        sentPayload.Should().NotBeNull();
        sentPayload!.Should().Contain("newPassword1!");
    }
}
