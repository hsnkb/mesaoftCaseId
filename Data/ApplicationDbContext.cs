using AffiliateApp.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AffiliateApp.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<ReferralToken> ReferralTokens => Set<ReferralToken>();
    public DbSet<LoginAttempt> LoginAttempts => Set<LoginAttempt>();
    public DbSet<BlockedIp> BlockedIps => Set<BlockedIp>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ReferralToken>(b =>
        {
            b.HasKey(x => x.Token);
            b.Property(x => x.Token).IsRequired();
        });

        builder.Entity<LoginAttempt>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.IpAddress).IsRequired();
        });

        builder.Entity<BlockedIp>(b =>
        {
            b.HasKey(x => x.IpAddress);
        });
    }
}