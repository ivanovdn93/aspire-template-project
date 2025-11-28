using Div.Identity.Application.Models.Requests;

namespace Div.Identity.Application.Models.Cache;

public sealed class PendingRegistration
{
    public required RegisterVerificationModelRequest Request { get; init; }
    public required string VerificationCode { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime ExpiresAt { get; init; }

    public int AttemptCount { get; set; }
}
