using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Numaish.Data;
using Numaish.Interfaces;
using Numaish.Models;
using Numaish.Services;
using Numaish.ViewModels.Account;

namespace Numaish.Controllers;

[Route("account")]
public sealed class AccountController : Controller
{
    private const string InvalidCredentialsMessage = "Invalid email or password.";
    private const string LockoutMessage = "Too many sign-in attempts. Please wait a few minutes and try again.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _db;
    private readonly IEmailService _emailService;
    private readonly IImageService _imageService;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext db,
        IEmailService emailService,
        IImageService imageService,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
        _emailService = emailService;
        _imageService = imageService;
        _logger = logger;
    }

    [HttpGet("register-visitor")]
    public IActionResult RegisterVisitor()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect("/");
        }

        return View(new RegisterVisitorViewModel());
    }

    [HttpPost("register-visitor")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterVisitor(RegisterVisitorViewModel model, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect("/");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            if (createResult.Errors.Any(e =>
                    e.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                return ShowNeutralCheckEmail(
                    "Check your inbox",
                    "If this email is available, we have sent a confirmation link valid for 24 hours. You can also sign in or ask for a fresh link below.");
            }

            AddIdentityErrors(createResult);
            return View(model);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, "Visitor");
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            AddIdentityErrors(roleResult);
            return View(model);
        }

        await QueueConfirmationEmailAsync(user, cancellationToken);

        return ShowNeutralCheckEmail(
            "Check your inbox",
            "Thank you for joining Numaish. We sent a confirmation link to your email address—it stays valid for 24 hours.");
    }

    [HttpGet("register-artist")]
    public IActionResult RegisterArtist()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect("/");
        }

        return View(new RegisterArtistViewModel());
    }

    [HttpPost("register-artist")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterArtist(RegisterArtistViewModel model, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect("/");
        }

        var linkCheck = ProfileLinkValidator.Validate(
            model.InstagramUrl,
            model.FacebookUrl,
            model.TikTokUrl,
            model.PortfolioUrl);

        if (!linkCheck.IsValid)
        {
            foreach (var (field, error) in linkCheck.FieldErrors)
            {
                ModelState.AddModelError(field, error);
            }

            if (linkCheck.SummaryError is not null)
            {
                ModelState.AddModelError(string.Empty, linkCheck.SummaryError);
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var displayName = model.DisplayName.Trim();
        var displayNameLower = displayName.ToLowerInvariant();
        var displayNameTaken = await _db.ArtistProfiles
            .AsNoTracking()
            .AnyAsync(p => p.DisplayName.ToLower() == displayNameLower, cancellationToken);

        if (displayNameTaken)
        {
            ModelState.AddModelError(nameof(model.DisplayName), "That artist display name is already taken.");
            return View(model);
        }

        string? savedPhotoUrl = null;
        if (model.ProfileImage is { Length: > 0 })
        {
            var photoResult = await _imageService.SaveProfileImageAsync(model.ProfileImage, cancellationToken);
            if (!photoResult.Succeeded)
            {
                ModelState.AddModelError(nameof(model.ProfileImage), photoResult.ErrorMessage ?? "Please choose a valid photo.");
                return View(model);
            }

            savedPhotoUrl = photoResult.PublicUrl;
        }

        var email = model.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var createResult = await _userManager.CreateAsync(user, model.Password);
            if (!createResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                _imageService.DeleteProfileImage(savedPhotoUrl);

                if (createResult.Errors.Any(e =>
                        e.Code is "DuplicateEmail" or "DuplicateUserName"))
                {
                    return ShowNeutralCheckEmail(
                        "Check your inbox",
                        "If this email is available, we have sent a confirmation link valid for 24 hours. You can also sign in or ask for a fresh link below.");
                }

                AddIdentityErrors(createResult);
                return View(model);
            }

            var roleResult = await _userManager.AddToRoleAsync(user, "Artist");
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                _imageService.DeleteProfileImage(savedPhotoUrl);
                AddIdentityErrors(roleResult);
                return View(model);
            }

            var profile = new ArtistProfile
            {
                UserId = user.Id,
                DisplayName = displayName,
                Bio = model.Bio.Trim(),
                City = model.City.Trim(),
                ProfileImageUrl = savedPhotoUrl,
                InstagramUrl = NormalizeOptional(model.InstagramUrl),
                FacebookUrl = NormalizeOptional(model.FacebookUrl),
                TikTokUrl = NormalizeOptional(model.TikTokUrl),
                PortfolioUrl = NormalizeOptional(model.PortfolioUrl),
                WhatsAppNumber = NormalizeOptional(model.WhatsAppNumber),
                ShowEmailPublicly = model.ShowEmailPublicly,
                CreatedAt = DateTime.UtcNow
            };

            _db.ArtistProfiles.Add(profile);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            _imageService.DeleteProfileImage(savedPhotoUrl);
            ModelState.AddModelError(nameof(model.DisplayName), "That artist display name is already taken.");
            return View(model);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            _imageService.DeleteProfileImage(savedPhotoUrl);
            throw;
        }

        await QueueConfirmationEmailAsync(user, cancellationToken);

        return ShowNeutralCheckEmail(
            "Check your inbox",
            "Your artist profile has been created. Please confirm your email address using the link we sent—it stays valid for 24 hours.");
    }

    [HttpGet("login")]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost("login")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            _logger.LogInformation("Failed sign-in attempt (unknown account).");
            ModelState.AddModelError(string.Empty, InvalidCredentialsMessage);
            return View(model);
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            _logger.LogWarning("Blocked sign-in attempt for locked account {UserId}.", user.Id);
            ModelState.AddModelError(string.Empty, LockoutMessage);
            return View(model);
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, model.Password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);
            _logger.LogInformation("Failed sign-in attempt for account {UserId}.", user.Id);

            if (await _userManager.IsLockedOutAsync(user))
            {
                ModelState.AddModelError(string.Empty, LockoutMessage);
            }
            else
            {
                ModelState.AddModelError(string.Empty, InvalidCredentialsMessage);
            }

            return View(model);
        }

        if (!await _userManager.IsEmailConfirmedAsync(user))
        {
            ViewData["ShowResendLink"] = true;
            ModelState.AddModelError(string.Empty, "Please confirm your email address before signing in.");
            return View(model);
        }

        await _userManager.ResetAccessFailedCountAsync(user);
        await _signInManager.SignInAsync(user, isPersistent: model.RememberMe);

        return RedirectToLocal(model.ReturnUrl);
    }

    [HttpPost("logout")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return Redirect("/");
    }

    [HttpGet("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
        {
            ViewData["Confirmed"] = false;
            return View();
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            ViewData["Confirmed"] = false;
            return View();
        }

        try
        {
            var decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
            var result = await _userManager.ConfirmEmailAsync(user, decodedToken);
            ViewData["Confirmed"] = result.Succeeded;
        }
        catch (FormatException)
        {
            ViewData["Confirmed"] = false;
        }

        return View();
    }

    [HttpGet("resend-confirmation")]
    public IActionResult ResendConfirmation() => View(new ResendConfirmationViewModel());

    [HttpPost("resend-confirmation")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("resend-confirmation")]
    public async Task<IActionResult> ResendConfirmation(ResendConfirmationViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is not null && !await _userManager.IsEmailConfirmedAsync(user))
        {
            await QueueConfirmationEmailAsync(user, cancellationToken);
        }

        return ShowNeutralCheckEmail(
            "Check your inbox",
            "If an unconfirmed account matches that email address, we have sent a fresh confirmation link valid for 24 hours.");
    }

    [HttpGet("forgot-password")]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost("forgot-password")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is not null && await _userManager.IsEmailConfirmedAsync(user))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var resetUrl = Url.Action(
                nameof(ResetPassword),
                "Account",
                new { userId = user.Id, token = encodedToken },
                Request.Scheme);

            if (!string.IsNullOrWhiteSpace(resetUrl) && !string.IsNullOrWhiteSpace(user.Email))
            {
                await _emailService.QueuePasswordResetAsync(
                    user.Email,
                    user.FullName,
                    resetUrl,
                    cancellationToken);
            }
        }

        return ShowNeutralCheckEmail(
            "Check your inbox",
            "If an active account matches that email address, we have sent a password reset link valid for 1 hour.");
    }

    [HttpGet("reset-password")]
    public IActionResult ResetPassword(string? userId, string? token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
        {
            ViewData["InvalidLink"] = true;
            return View(new ResetPasswordViewModel());
        }

        return View(new ResetPasswordViewModel
        {
            UserId = userId,
            Token = token
        });
    }

    [HttpPost("reset-password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByIdAsync(model.UserId);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "This reset link is invalid or has expired. Please request a new one.");
            return View(model);
        }

        string decodedToken;
        try
        {
            decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(model.Token));
        }
        catch (FormatException)
        {
            ModelState.AddModelError(string.Empty, "This reset link is invalid or has expired. Please request a new one.");
            return View(model);
        }

        var result = await _userManager.ResetPasswordAsync(user, decodedToken, model.Password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == "InvalidToken"))
            {
                ModelState.AddModelError(string.Empty, "This reset link is invalid or has expired. Please request a new one.");
            }
            else
            {
                AddIdentityErrors(result);
            }

            return View(model);
        }

        await _userManager.SetLockoutEndDateAsync(user, null);
        await _userManager.ResetAccessFailedCountAsync(user);

        TempData["AuthNotice"] = "Your password has been updated. Please sign in with your new password.";
        return RedirectToAction(nameof(Login));
    }

    private async Task QueueConfirmationEmailAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var confirmUrl = Url.Action(
            nameof(ConfirmEmail),
            "Account",
            new { userId = user.Id, token = encodedToken },
            Request.Scheme);

        if (!string.IsNullOrWhiteSpace(confirmUrl))
        {
            await _emailService.QueueEmailConfirmationAsync(
                user.Email,
                user.FullName,
                confirmUrl,
                cancellationToken);
        }
    }

    private IActionResult ShowNeutralCheckEmail(string title, string message)
    {
        ViewData["Heading"] = title;
        ViewData["Message"] = message;
        return View("CheckEmail");
    }

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return Redirect("/");
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            var friendly = error.Code switch
            {
                "PasswordTooShort" => "Password must be at least 8 characters long.",
                "PasswordRequiresUpper" => "Password must include at least one uppercase letter.",
                "PasswordRequiresLower" => "Password must include at least one lowercase letter.",
                "PasswordRequiresDigit" => "Password must include at least one number.",
                _ => "Please check your details and try again."
            };
            ModelState.AddModelError(string.Empty, friendly);
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
