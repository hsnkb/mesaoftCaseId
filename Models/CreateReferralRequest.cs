namespace AffiliateApp.Models;

public class CreateReferralRequest
{
    public int MaxUsage { get; set; } = 1;
    public int TtlDays { get; set; } = 30;
}