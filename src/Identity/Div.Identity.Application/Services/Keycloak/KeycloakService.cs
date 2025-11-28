using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Div.Common.Infrastructure;
using Div.Common.Localization;
using Div.Common.Models;
using Div.Common.Models.Responses;
using Div.Common.Services.Outbox;
using Div.Common.Settings;
using Div.Identity.Application.Models.Cache;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Models.Responses;
using Div.Identity.Application.Services.Crypto;
using Div.Identity.Application.Settings;
using Div.Identity.Application.Services.Verification;
using Div.Identity.Domain.Keycloak;
using Div.Notifications.Domain.Events;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Identity.Application.Services.Keycloak;

public sealed class KeycloakService(
    IKeycloakAdminClient keycloakAdminClient,
    IOptions<KeycloakSettings> options,
    IOptions<VerificationSettings> verificationOptions,
    IOptions<KafkaSettings> kafkaOptions,
    ILogger<KeycloakService> logger,
    IVerificationCodeStore verificationCodeStore,
    ICryptoRandomService cryptoRandomService,
    IOutboxService outboxService,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : IKeycloakService
{
    private readonly KeycloakSettings _settings = options.Value;
    private readonly VerificationSettings _verificationSettings = verificationOptions.Value;
    private readonly KafkaSettings _kafkaSettings = kafkaOptions.Value;

    private const string JsonMediaType = "application/json";

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task<ApiResponse<UserResponse>> CreateUserAsync(CreateUserRequest request)
    {
        string? createdUserId = null;
        try
        {
            var roleResult = await TryGetRoleAsync(request.Role);
            if (!roleResult.Success)
            {
                return ApiResponse<UserResponse>.Fail(roleResult.Error!);
            }

            var userPayload = new
            {
                username = request.Username,
                email = request.Email,
                firstName = request.FirstName,
                lastName = request.LastName,
                enabled = true,
                emailVerified = request.EmailVerified,
                credentials = new[]
                {
                    new
                    {
                        type = "password",
                        value = request.Password,
                        temporary = false
                    }
                }
            };

            using var response = await keycloakAdminClient.PostAsJsonAsync(RealmPath("users"), userPayload);
            response.EnsureSuccessStatusCode();

            createdUserId = ExtractEntityId(response.Headers.Location);
            if (createdUserId is null)
            {
                logger.LogError("Keycloak response did not contain a user id for {Username}", request.Username);
                return Failure<UserResponse>(ErrorCodes.UserCreationFailed);
            }

            var role = roleResult.Data!;
            var assignRoleResult = await AssignRoleToUserAsync(createdUserId, role);
            if (!assignRoleResult.Success)
            {
                await TryCleanupUserAsync(createdUserId, request.Username);
                return ApiResponse<UserResponse>.Fail(assignRoleResult.Error!);
            }

            var userResponse = new UserResponse(
                createdUserId,
                request.Username,
                request.Email,
                request.FirstName,
                request.LastName,
                request.Role);

            return ApiResponse<UserResponse>.Ok(userResponse);
        }
        catch (Exception ex)
        {
            if (!string.IsNullOrWhiteSpace(createdUserId))
            {
                await TryCleanupUserAsync(createdUserId, request.Username);
            }

            logger.LogError(ex, "Failed to create user {Username}", request.Username);
            return Failure<UserResponse>(ErrorCodes.UserCreationFailed);
        }
    }

    public async Task<ApiResponse<UserResponse>> GetUserAsync(string userId)
    {
        try
        {
            using var response = await keycloakAdminClient.GetAsync(RealmPath($"users/{userId}"));

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Failure<UserResponse>(ErrorCodes.UserNotFound);
            }

            response.EnsureSuccessStatusCode();

            await using var contentStream = await response.Content.ReadAsStreamAsync();

            var user = await JsonSerializer.DeserializeAsync<KeycloakUser>(
                contentStream,
                _jsonOptions
            );

            if (user == null)
            {
                return Failure<UserResponse>(ErrorCodes.DeserializationError);
            }

            var role = await GetUserRole(userId);

            if (string.IsNullOrEmpty(role))
            {
                return Failure<UserResponse>(ErrorCodes.GetRoleError);
            }

            var userResponse = new UserResponse(
                userId,
                user.Username,
                user.Email ?? string.Empty,
                user.FirstName ?? string.Empty,
                user.LastName ?? string.Empty,
                role);

            return ApiResponse<UserResponse>.Ok(userResponse);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get user {UserId}", userId);
            return Failure<UserResponse>(ErrorCodes.UserFetchFailed);
        }
    }

    public async Task<ApiResponse> UpdateUserAsync(string userId, UpdateUserRequest request)
    {
        try
        {
            var updateData = new Dictionary<string, string>();
            TryAdd(updateData, "email", request.Email);
            TryAdd(updateData, "firstName", request.FirstName);
            TryAdd(updateData, "lastName", request.LastName);

            if (updateData.Count == 0)
            {
                return ApiResponse.Ok();
            }

            using var content = CreateJsonContent(updateData);
            using var response = await keycloakAdminClient.PutAsync(
                RealmPath($"users/{userId}"),
                content
            );

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Failure(ErrorCodes.UserNotFound);
            }

            response.EnsureSuccessStatusCode();
            return ApiResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to update user {UserId}", userId);
            return Failure(ErrorCodes.UserUpdateFailed);
        }
    }

    public async Task<ApiResponse> DeleteUserAsync(string userId)
    {
        try
        {
            using var response = await keycloakAdminClient.DeleteAsync(
                RealmPath($"users/{userId}")
            );

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Failure(ErrorCodes.UserNotFound);
            }

            response.EnsureSuccessStatusCode();
            return ApiResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to delete user {UserId}", userId);
            return Failure(ErrorCodes.UserDeletionFailed);
        }
    }

    public async Task<ApiResponse> AssignRoleAsync(string userId, string roleName)
    {
        try
        {
            return await AssignRoleInternalAsync(userId, roleName);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to assign role {Role} to user {UserId}", roleName, userId);
            return Failure(ErrorCodes.RoleAssignmentFailed);
        }
    }

    public async Task<ApiResponse<UserResponse>> RegisterUserAsync(RegisterUserRequest request)
    {
        if (string.Equals(request.Role, "admin", StringComparison.OrdinalIgnoreCase))
        {
            return Failure<UserResponse>(ErrorCodes.InvalidRole);
        }

        string? createdUserId = null;
        try
        {
            var verifyCodeResponse = await VerifyCodeUserAsync(request.Email, request.VerifyCode);

            if (!verifyCodeResponse.Success)
            {
                return ApiResponse<UserResponse>.Fail(verifyCodeResponse.Error!);
            }

            var createRequest = new CreateUserRequest(
                request.Username,
                request.Password,
                request.Email,
                request.FirstName,
                request.LastName,
                request.Role,
                true);

            var response = await CreateUserAsync(createRequest);
            
            if (!response.Success)
            {
                return response;
            }

            createdUserId = response.Data?.Id;

            await unitOfWork.BeginTransactionIfNotExistAsync();

            try
            {
                await verificationCodeStore.RemoveAsync(verifyCodeResponse.Data!, CancellationToken.None);

                var userRegisteredEvent = new UserRegisteredEvent
                {
                    UserId = response.Data!.Id,
                    Username = response.Data.Username,
                    Email = response.Data.Email,
                    TelegramId = request.TelegramId,
                    Role = request.Role
                };
                
                await outboxService.AddMessageAsync(
                    GetTopicName(_kafkaSettings.Topics.UserRegistered), 
                    userRegisteredEvent);
                
                logger.LogInformation(
                    "User {Username} registered successfully.", 
                    request.Username);

                await unitOfWork.CommitAsync();
            }
            catch
            {
                await unitOfWork.RollbackAsync();
                await TryCleanupUserAsync(createdUserId, request.Username);
                createdUserId = null;
                throw;
            }
            
            return response;
        }
        catch (Exception ex)
        {
            await TryCleanupUserAsync(createdUserId, request.Username);
            logger.LogError(ex, "Failed to register user {Username}", request.Username);
            return Failure<UserResponse>(ErrorCodes.UserRegistrationFailed);
        }
    }

    private async Task TryCleanupUserAsync(string? userId, string username, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        var cleanupResult = await DeleteUserAsync(userId);
        if (!cleanupResult.Success)
        {
            logger.LogWarning(
                "Failed to rollback user {UserId} after registration failure for {Username}",
                userId,
                username);
        }
        else
        {
            logger.LogInformation(
                "Rolled back created user {UserId} after registration failure for {Username}",
                userId,
                username);
        }
    }

    private async Task<ApiResponse> AssignRoleInternalAsync(string userId, string roleName, CancellationToken cancellationToken = default)
    {
        var roleResult = await TryGetRoleAsync(roleName, ErrorCodes.RoleAssignmentFailed, cancellationToken);
        if (!roleResult.Success)
        {
            return ApiResponse.Fail(roleResult.Error!);
        }

        var role = roleResult.Data!;
        return await AssignRoleToUserAsync(userId, role, cancellationToken);
    }

    private async Task<ApiResponse> AssignRoleToUserAsync(string userId, KeycloakRole role, CancellationToken cancellationToken = default)
    {
        var payload = new[]
        {
            new
            {
                id = role.Id,
                name = role.Name
            }
        };

        using var response = await keycloakAdminClient.PostAsJsonAsync(
            RealmPath($"users/{userId}/role-mappings/realm"),
            payload,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogError(
                "Failed to assign role {Role} to user {UserId}. StatusCode: {StatusCode}",
                role.Name,
                userId,
                response.StatusCode);

            return Failure(ErrorCodes.RoleAssignmentFailed);
        }

        return ApiResponse.Ok();
    }

    private async Task<string?> GetUserRole(string userId, CancellationToken cancellationToken = default)
    {
        using var rolesResponse = await keycloakAdminClient.GetAsync(
            RealmPath($"users/{userId}/role-mappings/realm"),
            cancellationToken);

        if (!rolesResponse.IsSuccessStatusCode)
        {
            return null;
        }

        await using var rolesStream = await rolesResponse.Content.ReadAsStreamAsync(cancellationToken);
        if (rolesStream.Length == 0)
        {
            return null;
        }

        var roles = await JsonSerializer.DeserializeAsync<List<KeycloakRole>>(
                       rolesStream,
                       _jsonOptions,
                       cancellationToken) ?? [];

        return roles
            .Where(r => UserParams.ListUserRolesKeyCloak.Contains(r.Name.ToLowerInvariant()))
            .Select(r => r.Name.ToLowerInvariant())
            .FirstOrDefault();
    }

    public async Task<ApiResponse<string>> SendVerificationCodeAsync(
        RegisterVerificationModelRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userExistsResult = await UserExistsByEmailAsync(request.Email, cancellationToken);
            if (!userExistsResult.Success)
            {
                return ApiResponse<string>.Fail(userExistsResult.Error!);
            }

            if (userExistsResult.Data)
            {
                return Failure<string>(ErrorCodes.EmailAlreadyExists);
            }

            var cacheKey = BuildVerificationCacheKey(request.Email);
            var existingData = await verificationCodeStore.GetAsync(cacheKey, cancellationToken);
            if (existingData is not null)
            {
                if (existingData.ExpiresAt > dateTimeProvider.UtcNow)
                {
                    return Failure<string>(ErrorCodes.VerificationAlreadySent);
                }

                await verificationCodeStore.RemoveAsync(cacheKey, cancellationToken);
            }

            var verificationCode = cryptoRandomService.GetRandomInt32(100000, 999999).ToString();

            var nowDateTime = dateTimeProvider.UtcNow;
            var registrationData = new PendingRegistration
            {
                Request = request,
                VerificationCode = verificationCode,
                CreatedAt = nowDateTime,
                ExpiresAt = nowDateTime.AddMinutes(_verificationSettings.ExpiresLifetimeMinute),
                AttemptCount = 0
            };

            await verificationCodeStore.SetAsync(
                cacheKey,
                registrationData,
                TimeSpan.FromMinutes(_verificationSettings.ExpiresLifetimeMinute),
                cancellationToken);

            await outboxService.AddMessageAsync(
                GetTopicName(_kafkaSettings.Topics.SendVerificationCode),
                new UserSendEmailVerificationCodeEvent(request.Email, verificationCode),
                cancellationToken: cancellationToken);

            logger.LogInformation("Verification code sent to {Email}", request.Email);

            return ApiResponse<string>.Ok(
                $"Verification code sent to your email. Please enter it within {_verificationSettings.ExpiresLifetimeMinute} minutes.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send verification code to {Email}", request.Email);
            return Failure<string>(ErrorCodes.CodeSendFailed);
        }
    }

    private async Task<ApiResponse<string>> VerifyCodeUserAsync(string email, string code, CancellationToken cancellationToken = default)
    {
        try
        {
            var cacheKey = BuildVerificationCacheKey(email);

            var registrationData = await verificationCodeStore.GetAsync(cacheKey, cancellationToken);
            if (registrationData is null)
            {
                logger.LogWarning("Verification attempt with non-existent code for email {Email}", email);
                return Failure<string>(ErrorCodes.CodeNotFound);
            }

            if (registrationData.ExpiresAt < dateTimeProvider.UtcNow)
            {
                await verificationCodeStore.RemoveAsync(cacheKey, cancellationToken);
                logger.LogWarning("Expired verification code used for email {Email}", email);
                return Failure<string>(ErrorCodes.CodeExpired);
            }

            registrationData.AttemptCount++;
            if (registrationData.AttemptCount > _verificationSettings.RegistrationMaxAttemptCount)
            {
                await verificationCodeStore.RemoveAsync(cacheKey, cancellationToken);
                logger.LogWarning("Too many verification attempts for email {Email}", email);
                return Failure<string>(ErrorCodes.TooManyAttempts);
            }

            if (registrationData.VerificationCode != code)
            {
                var remainingTtl = registrationData.ExpiresAt - dateTimeProvider.UtcNow;
                if (remainingTtl <= TimeSpan.Zero)
                {
                    remainingTtl = TimeSpan.FromSeconds(1);
                }
                await verificationCodeStore.SetAsync(cacheKey, registrationData, remainingTtl, cancellationToken);

                logger.LogWarning(
                    "Invalid verification code attempt for email {Email} (attempt {AttemptCount})",
                    email,
                    registrationData.AttemptCount);

                return Failure<string>(ErrorCodes.InvalidCode);
            }

            return ApiResponse<string>.Ok(cacheKey);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to verify code for {Email}", email);
            return Failure<string>(ErrorCodes.VerificationFailed);
        }
    }

    private async Task<ApiResponse<bool>> UserExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return ApiResponse<bool>.Ok(false);
        }

        var usersPath = RealmPath("users");
        var requestUri = $"{usersPath}?email={Uri.EscapeDataString(email)}&exact=true";
        using var response = await keycloakAdminClient.GetAsync(requestUri, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return ApiResponse<bool>.Ok(false);
        }

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "Failed to check if user exists for email {Email}. StatusCode: {StatusCode}",
                email,
                response.StatusCode);

            return Failure<bool>(ErrorCodes.UserFetchFailed);
        }

        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var users = await JsonSerializer.DeserializeAsync<List<KeycloakUser>>(contentStream, _jsonOptions, cancellationToken);

        return ApiResponse<bool>.Ok(users is { Count: > 0 });
    }

    private string BuildVerificationCacheKey(string email)
        => $"{_verificationSettings.VerifyCodeHeaderString}{email}";

    private string RealmPath(string relativePath)
    {
        var trimmed = relativePath.TrimStart('/');
        return $"/admin/realms/{_settings.Realm}/{trimmed}";
    }

    private string GetTopicName(string topicName)
        => _kafkaSettings.Topics.GetFullTopicName(topicName);

    private static ApiResponse<T> Failure<T>(string errorCode)
        => ApiResponse<T>.Fail(new ErrorResponse(errorCode));

    private static ApiResponse Failure(string errorCode)
        => ApiResponse.Fail(new ErrorResponse(errorCode));

    private async Task<ApiResponse<KeycloakRole>> TryGetRoleAsync(
        string roleName,
        string nonSuccessErrorCode = ErrorCodes.RoleNotFound,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(roleName))
        {
            logger.LogWarning("Attempted to fetch a Keycloak role with an empty name.");
            return Failure<KeycloakRole>(ErrorCodes.RoleNotFound);
        }

        var normalizedRoleName = roleName.ToLowerInvariant();

        using var roleResponse = await keycloakAdminClient.GetAsync(
            RealmPath($"roles/{normalizedRoleName}"),
            cancellationToken);

        if (roleResponse.StatusCode == HttpStatusCode.NotFound)
        {
            return Failure<KeycloakRole>(ErrorCodes.RoleNotFound);
        }

        if (!roleResponse.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "Failed to fetch Keycloak role {RoleName}. StatusCode: {StatusCode}",
                normalizedRoleName,
                roleResponse.StatusCode);

            return Failure<KeycloakRole>(nonSuccessErrorCode);
        }

        await using var roleStream = await roleResponse.Content.ReadAsStreamAsync(cancellationToken);
        var role = await JsonSerializer.DeserializeAsync<KeycloakRole>(roleStream, _jsonOptions, cancellationToken);

        return role is null
            ? Failure<KeycloakRole>(ErrorCodes.RoleDeserializationError)
            : ApiResponse<KeycloakRole>.Ok(role);
    }

    private static StringContent CreateJsonContent(object payload)
        => new(JsonSerializer.Serialize(payload, _jsonOptions), Encoding.UTF8, JsonMediaType);

    private static void TryAdd(Dictionary<string, string> dictionary, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            dictionary[key] = value;
        }
    }

    private static string? ExtractEntityId(Uri? resourceLocation)
    {
        var segments = resourceLocation?.ToString()
            .Split('/', StringSplitOptions.RemoveEmptyEntries);

        return segments?.LastOrDefault();
    }
}
