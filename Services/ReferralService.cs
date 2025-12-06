using AffiliateApp.Data;
using AffiliateApp.Entities;
using Microsoft.EntityFrameworkCore;

namespace AffiliateApp.Services;

public class ReferralService : IReferralService
{
    private readonly ApplicationDbContext _db;
    public ReferralService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<ReferralToken> CreateTokenAsync(string? createdByUserId = null, int maxUsage = 1, TimeSpan? ttl = null)
    {
        var token = new ReferralToken
        {
            Token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.Add(ttl ?? TimeSpan.FromDays(30)),
            MaxUsage = maxUsage,
            AssignedRole = "Manager",
            IsActive = true
        };
        _db.ReferralTokens.Add(token);
        await _db.SaveChangesAsync();
        return token;
    }

    public async Task<ReferralToken?> ValidateTokenAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var rt = await _db.ReferralTokens.FirstOrDefaultAsync(x => x.Token == token && x.IsActive);
        if (rt == null) return null;
        if (rt.ExpiresAt < DateTime.UtcNow) return null;
        if (rt.UsageCount >= rt.MaxUsage) return null;
        return rt;
    }

    public async Task UseTokenAsync(ReferralToken token)
    {
        token.UsageCount++;
        if (token.UsageCount >= token.MaxUsage) token.IsActive = false;
        _db.ReferralTokens.Update(token);
        await _db.SaveChangesAsync();
    }

    public async Task<IEnumerable<ReferralToken>> ListTokensAsync()
    {
        return await _db.ReferralTokens.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToListAsync();
    }

    public async Task<bool> RevokeTokenAsync(string token)
    {
        var rt = await _db.ReferralTokens.FirstOrDefaultAsync(x => x.Token == token);
        if (rt == null) return false;
        rt.IsActive = false;
        _db.ReferralTokens.Update(rt);
        await _db.SaveChangesAsync();
        return true;
    }
}