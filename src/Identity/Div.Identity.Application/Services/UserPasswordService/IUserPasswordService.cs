using Div.Common.Models.Responses;
using Div.Identity.Application.Models.Requests;

namespace Div.Identity.Application.Services.UserPasswordService;

public interface IUserPasswordService
{
    Task<ApiResponse> StartResettingPassword(StartResetUserPasswordRequest request, CancellationToken ct = default);

    Task<ApiResponse> ResetPassword(ResetUserPasswordRequest request, CancellationToken ct = default);
}
