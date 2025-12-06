namespace AffiliateApp.Entities;

public class ReferralToken
{
    public string Token { get; set; } = null!;
    public string? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;
    public int UsageCount { get; set; } = 0;
    public int MaxUsage { get; set; } = 1;
    public string AssignedRole { get; set; } = "Manager";
}