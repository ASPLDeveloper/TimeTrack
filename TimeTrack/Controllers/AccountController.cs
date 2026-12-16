using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using TimeTrack.Web.Models;
using TimeTrack.Web.Services;
using TimeTrack.Web.ViewModels;

namespace TimeTrack.Web.Controllers;

public class AccountController : Controller
{
    private const int MaximumOtpAttempts = 5;
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ResetFlowLifetime = TimeSpan.FromMinutes(10);

    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IMemoryCache _cache;
    private readonly SmtpEmailSender _emailSender;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        IMemoryCache cache,
        SmtpEmailSender emailSender,
        ILogger<AccountController> logger)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _cache = cache;
        _emailSender = emailSender;
        _logger = logger;
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return Redirect(model.ReturnUrl);
            }

            return RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "Account locked due to repeated failed attempts. Try again later."
            : "Invalid email or password.");
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        return View(BuildProfileViewModel(user));
    }

    [HttpPost]
    public async Task<IActionResult> ChangePassword(ProfileViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        model.FullName = user.FullName;
        model.Email = user.Email ?? string.Empty;
        model.Designation = user.Designation;
        if (!ModelState.IsValid)
        {
            return View("Profile", model);
        }

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View("Profile", model);
        }

        await _signInManager.RefreshSignInAsync(user);
        TempData["Success"] = "Your password was changed successfully.";
        return RedirectToAction(nameof(Profile));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null || !user.IsActive || !user.EmailConfirmed || string.IsNullOrWhiteSpace(user.Email))
        {
            ModelState.AddModelError(nameof(model.Email), "We could not send the verification email. Please try again later or contact your administrator.");
            return View(model);
        }

        {
            var cacheKey = OtpCacheKey(user.Id);
            if (!_cache.TryGetValue(cacheKey, out OtpChallenge? _))
            {
                var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
                var expiresAt = DateTimeOffset.UtcNow.Add(OtpLifetime);
                _cache.Set(
                    cacheKey,
                    new OtpChallenge(HashOtp(user.Id, code), MaximumOtpAttempts, expiresAt),
                    new MemoryCacheEntryOptions { AbsoluteExpiration = expiresAt });

                try
                {
                    await _emailSender.SendAsync(
                        user.Email,
                        "TimeTrack password reset code",
                        $"Your TimeTrack password reset code is {code}. It expires in 10 minutes. If you did not request this, you can ignore this email.");
                }
                catch (SmtpException exception)
                {
                    _cache.Remove(cacheKey);
                    _logger.LogError(exception, "Could not send a password recovery OTP to user {UserId}.", user.Id);
                    ModelState.AddModelError(string.Empty, "We could not send the verification email. Please try again later or contact your administrator.");
                    return View(model);
                }
                catch (InvalidOperationException exception)
                {
                    _cache.Remove(cacheKey);
                    _logger.LogError(exception, "Could not send a password recovery OTP because email settings are invalid.");
                    ModelState.AddModelError(string.Empty, "We could not send the verification email. Please try again later or contact your administrator.");
                    return View(model);
                }
            }
        }

        return View("VerifyOtp", new VerifyOtpViewModel
        {
            Email = model.Email.Trim(),
            Message = "If an active account uses this email, a six-digit verification code has been sent. The code expires in 10 minutes."
        });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> VerifyOtp(VerifyOtpViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Message = "Enter the six-digit verification code sent to your email.";
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null
            || !user.IsActive
            || !user.EmailConfirmed
            || !_cache.TryGetValue(OtpCacheKey(user.Id), out OtpChallenge? challenge)
            || challenge is null)
        {
            ModelState.AddModelError(string.Empty, "The verification code is invalid or expired. Request a new code and try again.");
            return View(model);
        }

        var cacheKey = OtpCacheKey(user.Id);
        if (challenge.AttemptsRemaining <= 0)
        {
            ModelState.AddModelError(string.Empty, "The verification code is invalid or expired. Request a new code and try again.");
            return View(model);
        }

        var submittedHash = HashOtp(user.Id, model.Code);
        if (!CryptographicOperations.FixedTimeEquals(challenge.CodeHash, submittedHash))
        {
            var attemptsRemaining = challenge.AttemptsRemaining - 1;
            _cache.Set(
                cacheKey,
                challenge with { AttemptsRemaining = attemptsRemaining },
                new MemoryCacheEntryOptions { AbsoluteExpiration = challenge.ExpiresAt });

            ModelState.AddModelError(string.Empty, "The verification code is invalid or expired. Request a new code and try again.");
            return View(model);
        }

        _cache.Remove(cacheKey);
        var flowId = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
        _cache.Set(ResetFlowCacheKey(flowId), new PasswordResetFlow(user.Id, resetToken), ResetFlowLifetime);
        return View("ResetPassword", new ResetPasswordViewModel { FlowId = flowId });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var cacheKey = ResetFlowCacheKey(model.FlowId);
        if (!_cache.TryGetValue(cacheKey, out PasswordResetFlow? resetFlow) || resetFlow is null)
        {
            ModelState.AddModelError(string.Empty, "Password reset verification has expired. Request a new code.");
            return View(model);
        }

        var user = await _userManager.FindByIdAsync(resetFlow.UserId);
        if (user is null || !user.IsActive)
        {
            _cache.Remove(cacheKey);
            ModelState.AddModelError(string.Empty, "This account is unavailable. Contact your administrator.");
            return View(model);
        }

        var result = await _userManager.ResetPasswordAsync(user, resetFlow.IdentityToken, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        _cache.Remove(cacheKey);
        TempData["PasswordResetMessage"] = "Your password was reset successfully. Sign in with your new password.";
        return RedirectToAction(nameof(Login));
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private static ProfileViewModel BuildProfileViewModel(ApplicationUser user) => new()
    {
        FullName = user.FullName,
        Email = user.Email ?? string.Empty,
        Designation = user.Designation
    };

    private static string OtpCacheKey(string userId) => $"password-reset:otp:{userId}";

    private static string ResetFlowCacheKey(string flowId) => $"password-reset:flow:{flowId}";

    private static byte[] HashOtp(string userId, string code) =>
        SHA256.HashData(Encoding.UTF8.GetBytes($"{userId}:{code}"));

    private sealed record OtpChallenge(byte[] CodeHash, int AttemptsRemaining, DateTimeOffset ExpiresAt);

    private sealed record PasswordResetFlow(string UserId, string IdentityToken);
}
