using AffiliateApp.Models;
using AffiliateApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AffiliateApp.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly IReferralService _referralService;

    public AdminController(IReferralService referralService)
    {
        _referralService = referralService;
    }

    [HttpPost("referral/create")]
    public async Task<IActionResult> CreateReferral([FromBody] CreateReferralRequest req)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        var token = await _referralService.CreateTokenAsync(createdByUserId: User?.FindFirst("sub")?.Value, maxUsage: req.MaxUsage, ttl: TimeSpan.FromDays(req.TtlDays));
        return Ok(new { token = token.Token, expiresAt = token.ExpiresAt, maxUsage = token.MaxUsage });
    }

    [HttpGet("referral/list")]
    public async Task<IActionResult> ListReferrals()
    {
        var list = await _referralService.ListTokensAsync();
        return Ok(list);
    }

    [HttpPost("referral/revoke")]
    public async Task<IActionResult> Revoke([FromBody] RevokeReferralRequest req)
    {
        var ok = await _referralService.RevokeTokenAsync(req.Token);
        if (!ok) return NotFound();
        return Ok(new { revoked = true });
    }
}