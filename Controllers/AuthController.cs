using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AffiliateApp.Data;
using AffiliateApp.Entities;
using AffiliateApp.Models;
using AffiliateApp.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Caching.Distributed;

namespace AffiliateApp.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IReferralService _referralService;
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;
    private readonly IRecaptchaService _recaptcha;
    private readonly IDistributedCache? _cache;

    public AuthController(UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IReferralService referralService,
        ApplicationDbContext db,
        IConfiguration config,
        IRecaptchaService recaptcha,
        IDistributedCache? cache = null)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _referralService = referralService;
        _db = db;
        _config = config;
        _recaptcha = recaptcha;
        _cache = cache;
    }

    private string GetIp() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest model, [FromQuery] string? referral, [FromHeader(Name = "X-Recaptcha-Token")] string? recaptchaToken = null)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var recaptchaValid = await _recaptcha.VerifyAsync(recaptchaToken);
        if (!recaptchaValid) return BadRequest(new { message = "reCAPTCHA verification failed." });

        var existing = await _userManager.FindByEmailAsync(model.Email);
        if (existing != null) return BadRequest(new { message = "Email already registered" });

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            DisplayName = model.DisplayName
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded) return BadRequest(result.Errors);

        string role = "Customer";
        if (!string.IsNullOrWhiteSpace(referral))
        {
            var token = await _referralService.ValidateTokenAsync(referral);
            if (token == null) return BadRequest(new { message = "Invalid or expired referral token" });

            role = token.AssignedRole ?? "Manager";
            await _referralService.UseTokenAsync(token);
        }

        await _userManager.AddToRoleAsync(user, role);

        return Ok(new { success = true, role });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest model, [FromHeader(Name = "X-Recaptcha-Token")] string? recaptchaToken = null)
    {
        var ip = GetIp();

        // Check Redis cache for block
        if (_cache != null)
        {
            var blocked = await _cache.GetStringAsync($"blocked:" + ip);
            if (!string.IsNullOrEmpty(blocked))
            {
                return Forbid($"IP blocked until {blocked} (cache).");
            }
        }
        else
        {
            var blockedDb = await _db.BlockedIps.FirstOrDefaultAsync(x => x.IpAddress == ip && x.BlockedUntil > DateTime.UtcNow);
            if (blockedDb != null)
            {
                return Forbid($"IP blocked until {blockedDb.BlockedUntil}.");
            }
        }

        var recaptchaValid = await _recaptcha.VerifyAsync(recaptchaToken);
        if (!recaptchaValid) return BadRequest(new { message = "reCAPTCHA verification failed." });

        var user = await _userManager.FindByEmailAsync(model.Email);
        var signInResult = await _signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: true);

        // Record attempt in DB
        _db.LoginAttempts.Add(new LoginAttempt
        {
            IpAddress = ip,
            UserId = user?.Id,
            Successful = signInResult.Succeeded,
            Timestamp = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        if (!signInResult.Succeeded)
        {
            if (_cache != null)
            {
                var key = $"fail:" + ip;
                var current = await _cache.GetStringAsync(key);
                int fails = 0;
                if (!string.IsNullOrEmpty(current)) int.TryParse(current, out fails);
                fails++;
                await _cache.SetStringAsync(key, fails.ToString(), new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1)
                });

                if (fails >= 10)
                {
                    var blockedUntil = DateTime.UtcNow.AddHours(1);
                    await _cache.SetStringAsync($"blocked:" + ip, blockedUntil.ToString("o"), new DistributedCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1)
                    });

                    _db.BlockedIps.Add(new BlockedIp
                    {
                        IpAddress = ip,
                        BlockedUntil = blockedUntil,
                        Reason = "Too many failed login attempts (cache)"
                    });
                    await _db.SaveChangesAsync();

                    return Forbid("IP temporarily blocked due to many failed attempts.");
                }
            }
            else
            {
                var cutoff = DateTime.UtcNow.AddHours(-1);
                var fails = await _db.LoginAttempts
                    .Where(x => x.IpAddress == ip && !x.Successful && x.Timestamp >= cutoff)
                    .CountAsync();

                if (fails >= 10)
                {
                    _db.BlockedIps.Add(new BlockedIp
                    {
                        IpAddress = ip,
                        BlockedUntil = DateTime.UtcNow.AddHours(1),
                        Reason = "Too many failed login attempts"
                    });
                    await _db.SaveChangesAsync();
                    return Forbid("IP temporarily blocked due to many failed attempts.");
                }
            }

            return Unauthorized(new AuthResponse { Success = false, Message = "Invalid credentials" });
        }

        // Create JWT
        var roles = await _userManager.GetRolesAsync(user!);
        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, user!.Id),
            new Claim(ClaimTypes.Name, user.UserName ?? ""),
            new Claim("displayName", user.DisplayName ?? "")
        };
        foreach (var r in roles) claims.Add(new Claim(ClaimTypes.Role, r));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"] ?? "ReplaceThisWithAStrongKey!"));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"] ?? "AffiliateApp",
            audience: null,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(6),
            signingCredentials: creds
        );

        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        return Ok(new AuthResponse { Success = true, Token = tokenString });
    }
}
