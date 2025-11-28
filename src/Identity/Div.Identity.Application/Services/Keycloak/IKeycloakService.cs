using Div.Common.Models.Responses;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Models.Responses;

namespace Div.Identity.Application.Services.Keycloak;

public interface IKeycloakService
{
    Task<ApiResponse<UserResponse>> CreateUserAsync(CreateUserRequest request);
    
    Task<ApiResponse<UserResponse>> GetUserAsync(string userId);
    
    Task<ApiResponse> UpdateUserAsync(string userId, UpdateUserRequest request);
    
    Task<ApiResponse> DeleteUserAsync(string userId);
    
    Task<ApiResponse> AssignRoleAsync(string userId, string roleName);
    
    Task<ApiResponse<UserResponse>> RegisterUserAsync(RegisterUserRequest request);
    
    Task<ApiResponse<string>> SendVerificationCodeAsync(RegisterVerificationModelRequest request, CancellationToken cancellationToken = default);
}
