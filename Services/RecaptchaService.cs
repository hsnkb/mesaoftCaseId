using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;

namespace AffiliateApp.Services;

public class RecaptchaService : IRecaptchaService
{
    private readonly IHttpClientFactory _http;
    private readonly string? _secret;

    public RecaptchaService(IHttpClientFactory http, IConfiguration cfg)
    {
        _http = http;
        _secret = cfg["Recaptcha:Secret"];
    }

    public async Task<bool> VerifyAsync(string? recaptchaToken)
    {
        if (string.IsNullOrWhiteSpace(_secret))
            return true; // If secret not configured, treat as disabled
        if (string.IsNullOrWhiteSpace(recaptchaToken))
            return false;

        var client = _http.CreateClient();
        var resp = await client.PostAsJsonAsync($"https://www.google.com/recaptcha/api/siteverify", new
        {
            secret = _secret,
            response = recaptchaToken
        });

        if (!resp.IsSuccessStatusCode) return false;
        var result = await resp.Content.ReadFromJsonAsync<RecaptchaResponse>();
        return result?.Success == true && (result.Score == null || result.Score >= 0.3);
    }

    private class RecaptchaResponse
    {
        public bool Success { get; set; }
        public double? Score { get; set; }
        public string? Action { get; set; }
        public string? Challenge_ts { get; set; }
        public string? Hostname { get; set; }
        public string[]? ErrorCodes { get; set; }
    }
}