using AffiliateApp.Entities;

namespace AffiliateApp.Services;

public interface IReferralService
{
    Task<ReferralToken> CreateTokenAsync(string? createdByUserId = null, int maxUsage = 1, TimeSpan? ttl = null);
    Task<ReferralToken?> ValidateTokenAsync(string token);
    Task UseTokenAsync(ReferralToken token);
    Task<IEnumerable<ReferralToken>> ListTokensAsync();
    Task<bool> RevokeTokenAsync(string token);
}