namespace AffiliateApp.Services;

public interface IRecaptchaService
{
    Task<bool> VerifyAsync(string? recaptchaToken);
}