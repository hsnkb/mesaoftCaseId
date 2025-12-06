namespace AffiliateApp.Entities;

public class LoginAttempt
{
    public int Id { get; set; }
    public string IpAddress { get; set; } = null!;
    public string? UserId { get; set; }
    public bool Successful { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}