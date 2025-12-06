namespace AffiliateApp.Entities;

public class BlockedIp
{
    public string IpAddress { get; set; } = null!;
    public DateTime BlockedUntil { get; set; }
    public string? Reason { get; set; }
}