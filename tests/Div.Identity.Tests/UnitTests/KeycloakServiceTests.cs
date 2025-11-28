using System.Net;
using System.Text;
using System.Text.Json;
using Div.Common.Infrastructure;
using Div.Common.Localization;
using Div.Common.Models.Responses;
using Div.Common.Services.Outbox;
using Div.Common.Settings;
using Div.Identity.Application.Models.Cache;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Models.Responses;
using Div.Identity.Application.Services.Crypto;
using Div.Identity.Application.Services.Keycloak;
using Div.Identity.Application.Services.Verification;
using Div.Identity.Application.Settings;
using Div.Identity.Domain.Keycloak;
using Div.Notifications.Domain.Events;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Div.Identity.Tests.UnitTests;

public class KeycloakServiceTests
{
    private readonly IKeycloakAdminClient _adminClient = Substitute.For<IKeycloakAdminClient>();
    private readonly IVerificationCodeStore _verificationStore = Substitute.For<IVerificationCodeStore>();
    private readonly ICryptoRandomService _cryptoRandomService = Substitute.For<ICryptoRandomService>();
    private readonly IOutboxService _outboxService = Substitute.For<IOutboxService>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly KeycloakService _service;
    private readonly VerificationSettings _verificationSettings;

    public KeycloakServiceTests()
    {
        var now = DateTime.UtcNow;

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

        var verificationOptions = Options.Create(new VerificationSettings
        {
            VerifyCodeHeaderString = "verification_code_",
            RegistrationMaxAttemptCount = 5,
            ExpiresLifetimeMinute = 10
        });
        _verificationSettings = verificationOptions.Value;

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

        var logger = Substitute.For<ILogger<KeycloakService>>();

        _dateTimeProvider.UtcNow.Returns(now);

        _service = new KeycloakService(
            _adminClient,
            keycloakOptions,
            verificationOptions,
            kafkaOptions,
            logger,
            _verificationStore,
            _cryptoRandomService,
            _outboxService,
            _unitOfWork,
            _dateTimeProvider);
    }

    [Fact]
    public async Task CreateUserAsync_ShouldCleanupUser_WhenRoleAssignmentFails()
    {
        ConfigureRoleFetch("user", new KeycloakRole { Id = "role-id", Name = "user" });
        ConfigureUserCreation("new-user-id");

        _adminClient.PostAsJsonAsync(
                "/admin/realms/test-realm/users/new-user-id/role-mappings/realm",
                Arg.Any<object>(),
                Arg.Any<CancellationToken>())
            .Returns(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        _adminClient.DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HttpResponseMessage(HttpStatusCode.NoContent));

        var request = new CreateUserRequest(
            "user",
            "Password1!",
            "user@example.com",
            "First",
            "Last",
            "user");

        var response = await _service.CreateUserAsync(request);

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.RoleAssignmentFailed);

        await _adminClient.Received(1).DeleteAsync(
            "/admin/realms/test-realm/users/new-user-id",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterUserAsync_ShouldRejectWhenVerificationAttemptsExceeded()
    {
        const string email = "user@example.com";
        const string code = "111111";
        var cacheKey = $"{_verificationSettings.VerifyCodeHeaderString}{email}";

        var registration = new PendingRegistration
        {
            Request = new RegisterVerificationModelRequest(email),
            VerificationCode = code,
            CreatedAt = _dateTimeProvider.UtcNow,
            ExpiresAt = _dateTimeProvider.UtcNow.AddMinutes(5),
            AttemptCount = _verificationSettings.RegistrationMaxAttemptCount
        };

        _verificationStore.GetAsync(cacheKey, Arg.Any<CancellationToken>()).Returns(registration);

        var request = new RegisterUserRequest("user", email, null, "First", "Last", "Password1!", "user", code);

        var response = await _service.RegisterUserAsync(request);

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.TooManyAttempts);

        await _verificationStore.Received(1).RemoveAsync(cacheKey, Arg.Any<CancellationToken>());
        await _adminClient.DidNotReceive().PostAsJsonAsync<object>(
            Arg.Any<string>(),
            Arg.Any<object>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterUserAsync_ShouldRollbackAndCleanup_WhenOutboxFails()
    {
        const string email = "user@example.com";
        const string code = "222222";
        var cacheKey = $"{_verificationSettings.VerifyCodeHeaderString}{email}";

        var registration = new PendingRegistration
        {
            Request = new RegisterVerificationModelRequest(email),
            VerificationCode = code,
            CreatedAt = _dateTimeProvider.UtcNow,
            ExpiresAt = _dateTimeProvider.UtcNow.AddMinutes(5),
            AttemptCount = 0
        };

        _verificationStore.GetAsync(cacheKey, Arg.Any<CancellationToken>()).Returns(registration);

        ConfigureRoleFetch("user", new KeycloakRole { Id = "role-id", Name = "user" });
        ConfigureUserCreation("new-user-id");

        _adminClient.PostAsJsonAsync(
                "/admin/realms/test-realm/users/new-user-id/role-mappings/realm",
                Arg.Any<object>(),
                Arg.Any<CancellationToken>())
            .Returns(new HttpResponseMessage(HttpStatusCode.NoContent));

        _outboxService.AddMessageAsync(
                Arg.Any<string>(),
                Arg.Any<UserRegisteredEvent>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Guid>(new InvalidOperationException("outbox failure")));

        _adminClient.DeleteAsync(
                "/admin/realms/test-realm/users/new-user-id",
                Arg.Any<CancellationToken>())
            .Returns(new HttpResponseMessage(HttpStatusCode.NoContent));

        var request = new RegisterUserRequest("user", email, "tg", "First", "Last", "Password1!", "user", code);

        var response = await _service.RegisterUserAsync(request);

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.UserRegistrationFailed);

        await _unitOfWork.Received(1).BeginTransactionIfNotExistAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await _verificationStore.Received(1).RemoveAsync(cacheKey, Arg.Any<CancellationToken>());
        await _adminClient.Received(1).DeleteAsync("/admin/realms/test-realm/users/new-user-id", Arg.Any<CancellationToken>());
    }

    private void ConfigureRoleFetch(string roleName, KeycloakRole role)
    {
        var payload = JsonSerializer.Serialize(role);
        var content = new StringContent(payload, Encoding.UTF8, "application/json");

        _adminClient.GetAsync(
                $"/admin/realms/test-realm/roles/{roleName}",
                Arg.Any<CancellationToken>())
            .Returns(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = content
            });
    }

    private void ConfigureUserCreation(string userId)
    {
        var createResponse = new HttpResponseMessage(HttpStatusCode.Created);
        createResponse.Headers.Location = new Uri($"https://keycloak.test/admin/realms/test-realm/users/{userId}");

        _adminClient.PostAsJsonAsync(
                "/admin/realms/test-realm/users",
                Arg.Any<object>(),
                Arg.Any<CancellationToken>())
            .Returns(createResponse);
    }
}
