using System.Text;
using CampusConnect.Application.Interfaces;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.Contracts;
using CampusConnect.Web.Middleware;
using CampusConnect.Web.ViewModels.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;

namespace CampusConnect.Web.Controllers;

/// <summary>
/// Interactive authentication using cookies. The API equivalent lives in
/// Controllers/Api/AuthController and issues JWTs instead.
/// </summary>
[Route("Account")]
public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailSender emailSender,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailSender = emailSender;
        _logger = logger;
    }

    [HttpGet("Login")]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["Title"] = "Sign in";
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    /// <summary>
    /// Signs the user in with a cookie containing their full role and scope claims.
    /// </summary>
    [HttpPost("Login")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    // The credential throttle existed but only the API login opted into it, so the primary
    // interactive form — the one a password guesser would actually use — was unthrottled.
    // Identity locks the *account* after five failures; that is per-account, so it does nothing
    // against credential stuffing across many addresses and lets an attacker lock a known user
    // out at will. This caps attempts per client address.
    [EnableRateLimiting(ApiRateLimits.Auth)]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        ViewData["Title"] = "Sign in";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            model.Email,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            // Deactivating an account has to actually deny access. The API login checks
            // IsActive; this one did not, so an administrator disabling a departing staff
            // member's account had no effect on the web UI at all — the user signed in and
            // received a cookie carrying every role and scope claim.
            var signedIn = await _userManager.FindByEmailAsync(model.Email);

            if (signedIn is null || !signedIn.IsActive)
            {
                await _signInManager.SignOutAsync();

                _logger.LogWarning(
                    "Sign-in refused for deactivated account {Email}.", model.Email);

                // Same wording as a bad password: an inactive account must not be
                // distinguishable from a wrong credential by an unauthenticated caller.
                ModelState.AddModelError(string.Empty, "Invalid email or password.");

                return View(model);
            }

            _logger.LogInformation("User {Email} signed in", model.Email);

            // Only local URLs are honoured, so a crafted ?returnUrl cannot be used
            // as an open redirect after login.
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToAction("Index", "Home");
        }

        if (result.IsLockedOut)
        {
            _logger.LogWarning("Lockout triggered for {Email}", model.Email);
            ModelState.AddModelError(string.Empty,
                "Too many failed attempts. This account is temporarily locked. Try again in 5 minutes.");
            return View(model);
        }

        // Deliberately vague: never reveal whether the email exists.
        ModelState.AddModelError(string.Empty, "Invalid email or password.");
        return View(model);
    }

    [HttpGet("Register")]
    [AllowAnonymous]
    public IActionResult Register()
    {
        ViewData["Title"] = "Create account";
        return View(new RegisterViewModel());
    }

    /// <summary>
    /// Self-registration creates an account with NO role. Role assignment is an
    /// administrative action, so a user cannot self-grant Teacher or Admin by registering.
    /// </summary>
    [HttpPost("Register")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        ViewData["Title"] = "Create account";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            FullName = model.FullName.Trim(),
            EmailConfirmed = false
        };

        var result = await _userManager.CreateAsync(user, model.Password);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        // Self-registration intentionally grants no role. An administrator assigns one.
        _logger.LogInformation(
            "Account created for {Email}. Awaiting role assignment.", model.Email);

        TempData["StatusMessage"] =
            "Account created. An administrator must assign your role before you can sign in.";

        return RedirectToAction(nameof(Login));
    }

    [HttpPost("Logout")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var email = User.Identity?.Name;
        await _signInManager.SignOutAsync();

        _logger.LogInformation("User {Email} signed out", email);

        return RedirectToAction("Index", "Home");
    }

    [HttpGet("ForgotPassword")]
    [AllowAnonymous]
    public IActionResult ForgotPassword()
    {
        ViewData["Title"] = "Forgot password";
        return View(new ForgotPasswordViewModel());
    }

    [HttpPost("ForgotPassword")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    // Shares the same per-address budget as sign-in: this endpoint sends mail and mints a
    // reset token on every call, so leaving it unthrottled makes it a cheap amplification and
    // enumeration primitive.
    [EnableRateLimiting(ApiRateLimits.Auth)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        ViewData["Title"] = "Forgot password";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);

        // The response is identical whether or not the address exists, so this form
        // cannot be used to enumerate registered users.
        if (user is not null)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

            var resetUrl = Url.Action(
                nameof(ResetPassword),
                "Account",
                new { email = model.Email, token = encoded },
                Request.Scheme, Request.Host.ToString()) ?? string.Empty;

            // The token is delivered by email and is deliberately NOT logged.
            //
            // It used to be written to the Information log with the comment "(development)",
            // but nothing gated that on the environment: the Base64Url value is reversible, not
            // encrypted, and Serilog writes Information to the console, the rolling file and the
            // optional SQL sink. Anyone with log access — support, an aggregator, a backup, a
            // read-only DB account — could reset any account, including SuperAdmin, for the
            // token's one-day lifetime. Logging the address and a correlation id is enough to
            // trace the request.
            await _emailSender.SendAsync(
                model.Email,
                "Reset your CampusConnect password",
                $"""
                 <p>A password reset was requested for this address.</p>
                 <p><a href="{resetUrl}">Choose a new password</a></p>
                 <p>If you did not request this, you can ignore this message.</p>
                 """,
                HttpContext.RequestAborted);

            _logger.LogInformation(
                "Password reset email dispatched for {Email}. Correlation {CorrelationId}.",
                model.Email,
                CorrelationIdMiddleware.GetCorrelationId(HttpContext));
        }
        else
        {
            _logger.LogInformation(
                "Password reset requested for unknown address {Email}", model.Email);
        }

        TempData["StatusMessage"] =
            "If that email is registered, a reset link has been sent.";

        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }

    [HttpGet("ForgotPasswordConfirmation")]
    [AllowAnonymous]
    public IActionResult ForgotPasswordConfirmation()
    {
        ViewData["Title"] = "Check your email";
        return View();
    }

    [HttpGet("ResetPassword")]
    [AllowAnonymous]
    public IActionResult ResetPassword(string? token = null)
    {
        ViewData["Title"] = "Reset password";

        if (string.IsNullOrEmpty(token))
        {
            ModelState.AddModelError(string.Empty, "This reset link is invalid.");
            return View(new ResetPasswordViewModel());
        }

        return View(new ResetPasswordViewModel { Token = token });
    }

    [HttpPost("ResetPassword")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        ViewData["Title"] = "Reset password";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        string decodedToken;
        try
        {
            decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(model.Token));
        }
        catch (FormatException)
        {
            ModelState.AddModelError(string.Empty, "This reset link is invalid or has expired.");
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);

        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "This reset link is invalid or has expired.");
            return View(model);
        }

        var result = await _userManager.ResetPasswordAsync(user, decodedToken, model.Password);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        // Updating the security stamp invalidates every existing session for this user.
        await _signInManager.SignOutAsync();
        await _userManager.UpdateSecurityStampAsync(user);

        _logger.LogInformation("Password reset completed for {Email}", model.Email);

        TempData["StatusMessage"] = "Your password has been reset. Please sign in.";
        return RedirectToAction(nameof(Login));
    }

    /// <summary>
    /// Exposes the correlation id so support can correlate a user-visible error with
    /// the matching structured log entries.
    /// </summary>
    protected string CorrelationId => CorrelationIdMiddleware.GetCorrelationId(HttpContext);

    [HttpGet("ChangePassword")]
    [Authorize]
    public IActionResult ChangePassword()
    {
        ViewData["Title"] = "Change password";
        return View(new ChangePasswordViewModel());
    }

    [HttpPost("ChangePassword")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        ViewData["Title"] = "Change password";

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await _userManager.ChangePasswordAsync(
            user, model.CurrentPassword, model.NewPassword);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        // Keep the current session signed in after an explicit password change.
        await _signInManager.RefreshSignInAsync(user);

        _logger.LogInformation("Password changed for {Email}", user.Email);
        TempData["StatusMessage"] = "Your password has been changed.";

        return RedirectToAction("Index", "Home");
    }

    /// <summary>
    /// Friendly "you cannot view this page" screen.
    /// </summary>
    /// <remarks>
    /// Deliberately returns 200 with an explanatory body. Returning 403 here produces a
    /// raw error page for the user and, in some browsers, a second confusing error when
    /// the browser re-requests the response. The original denial is already logged.
    /// </remarks>
    [HttpGet("AccessDenied")]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        ViewData["Title"] = "Access denied";

        _logger.LogWarning(
            "Access denied for {User} on {Path}",
            User.Identity?.Name ?? "anonymous",
            Request.Path);

        return View();
    }

    [HttpGet("ConfirmEmail")]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? code)
    {
        ViewData["Title"] = "Confirm email";

        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(code))
        {
            return View("ConfirmEmailFailed");
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return View("ConfirmEmailFailed");
        }

        string decodedCode;
        try
        {
            decodedCode = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return View("ConfirmEmailFailed");
        }

        var result = await _userManager.ConfirmEmailAsync(user, decodedCode);

        return result.Succeeded ? View("ConfirmEmailSuccess") : View("ConfirmEmailFailed");
    }
}