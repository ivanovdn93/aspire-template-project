using System.Security.Claims;
using Div.Identity.Domain.Entities;

namespace Div.Identity.Application.Abstractions.Security;

public interface IJwtProvider
{
    string GenerateResetPasswordToken(UserEntity userEntity);

    Task<VerifyingResult> VerifyResetPasswordTokenAndGetClaims(string resetToken);
    
    public class VerifyingResult(bool isVerified, Claim[]? claims = null)
    {
        public bool IsVerified { get; } = isVerified;
        public Claim[]? Claims { get; } = claims;
    }
}
