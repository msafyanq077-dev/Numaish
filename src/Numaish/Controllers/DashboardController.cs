using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Numaish.Data;
using Numaish.Interfaces;
using Numaish.Models;
using Numaish.Models.Enums;
using Numaish.Services;
using Numaish.ViewModels.Dashboard;

namespace Numaish.Controllers;

[Authorize(Roles = "Artist")]
[Route("dashboard")]
public sealed class DashboardController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IImageService _imageService;
    private readonly IArtworkService _artworkService;

    public DashboardController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IImageService imageService,
        IArtworkService artworkService)
    {
        _db = db;
        _userManager = userManager;
        _imageService = imageService;
        _artworkService = artworkService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        string? tab = "available",
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        var model = await _artworkService.GetDashboardAsync(userId, tab, page, cancellationToken);
        return View(model);
    }

    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        var profile = await _db.ArtistProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        if (profile is null)
        {
            return NotFound();
        }

        var model = new EditArtistProfileViewModel
        {
            DisplayName = profile.DisplayName,
            Bio = profile.Bio,
            City = profile.City,
            InstagramUrl = profile.InstagramUrl,
            FacebookUrl = profile.FacebookUrl,
            TikTokUrl = profile.TikTokUrl,
            PortfolioUrl = profile.PortfolioUrl,
            WhatsAppNumber = profile.WhatsAppNumber,
            ShowEmailPublicly = profile.ShowEmailPublicly,
            CurrentProfileImageUrl = profile.ProfileImageUrl,
            UploadsSuspendedUntil = profile.UploadsSuspendedUntil
        };

        return View(model);
    }

    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(EditArtistProfileViewModel model, CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        // Ownership is always derived from the signed-in account — never from form input.
        var profile = await _db.ArtistProfiles
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        if (profile is null)
        {
            return NotFound();
        }

        model.CurrentProfileImageUrl = profile.ProfileImageUrl;
        model.UploadsSuspendedUntil = profile.UploadsSuspendedUntil;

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
        var duplicateName = await _db.ArtistProfiles
            .AsNoTracking()
            .AnyAsync(p => p.Id != profile.Id && p.DisplayName.ToLower() == displayNameLower, cancellationToken);

        if (duplicateName)
        {
            ModelState.AddModelError(nameof(model.DisplayName), "That artist display name is already taken.");
            return View(model);
        }

        var oldPhotoUrl = profile.ProfileImageUrl;
        string? newPhotoUrl = null;
        var deleteOldPhoto = false;

        if (model.ProfileImage is { Length: > 0 })
        {
            var photoResult = await _imageService.SaveProfileImageAsync(model.ProfileImage, cancellationToken);
            if (!photoResult.Succeeded)
            {
                ModelState.AddModelError(nameof(model.ProfileImage), photoResult.ErrorMessage ?? "Please choose a valid photo.");
                return View(model);
            }

            newPhotoUrl = photoResult.PublicUrl;
            profile.ProfileImageUrl = newPhotoUrl;
            deleteOldPhoto = !string.IsNullOrWhiteSpace(oldPhotoUrl);
        }
        else if (model.RemoveProfileImage && !string.IsNullOrWhiteSpace(oldPhotoUrl))
        {
            profile.ProfileImageUrl = null;
            deleteOldPhoto = true;
        }

        profile.DisplayName = displayName;
        profile.Bio = model.Bio.Trim();
        profile.City = model.City.Trim();
        profile.InstagramUrl = NormalizeOptional(model.InstagramUrl);
        profile.FacebookUrl = NormalizeOptional(model.FacebookUrl);
        profile.TikTokUrl = NormalizeOptional(model.TikTokUrl);
        profile.PortfolioUrl = NormalizeOptional(model.PortfolioUrl);
        profile.WhatsAppNumber = NormalizeOptional(model.WhatsAppNumber);
        profile.ShowEmailPublicly = model.ShowEmailPublicly;

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            _imageService.DeleteProfileImage(newPhotoUrl);
            ModelState.AddModelError(nameof(model.DisplayName), "That artist display name is already taken.");
            return View(model);
        }

        if (deleteOldPhoto)
        {
            _imageService.DeleteProfileImage(oldPhotoUrl);
        }

        TempData["ProfileNotice"] = "Your artist profile has been updated.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet("artworks/new")]
    public async Task<IActionResult> UploadArtwork(CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        var model = new UploadArtworkViewModel();
        await PopulateUploadViewModelAsync(model, userId, cancellationToken);

        if (string.IsNullOrWhiteSpace(model.City) && model.CanUpload)
        {
            var city = await _db.ArtistProfiles
                .AsNoTracking()
                .Where(p => p.UserId == userId)
                .Select(p => p.City)
                .FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(city))
            {
                model.City = city;
            }
        }

        return View(model);
    }

    [HttpPost("artworks/new")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(55_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 55_000_000)]
    public async Task<IActionResult> UploadArtwork(
        UploadArtworkViewModel model,
        CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        var eligibility = await _artworkService.GetUploadEligibilityAsync(userId, cancellationToken);
        if (!eligibility.CanUpload)
        {
            await PopulateUploadViewModelAsync(model, userId, cancellationToken);
            return View(model);
        }

        if (!model.OriginalDeclarationAccepted && ModelState.IsValid)
        {
            ModelState.AddModelError(
                nameof(model.OriginalDeclarationAccepted),
                "You must accept the original-work declaration.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateUploadViewModelAsync(model, userId, cancellationToken);
            return View(model);
        }

        var result = await _artworkService.CreateArtworkAsync(userId, model, cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                result.FieldName ?? string.Empty,
                result.ErrorMessage ?? "We could not publish this artwork. Please review your details and try again.");

            await PopulateUploadViewModelAsync(model, userId, cancellationToken);
            return View(model);
        }

        TempData["DashboardNotice"] = "Your artwork has been published to the gallery.";
        return RedirectToAction(nameof(Index), new { tab = "available" });
    }

    [HttpGet("artworks/{id:int}/edit")]
    public async Task<IActionResult> EditArtwork(int id, CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        var model = await _artworkService.GetArtworkForEditAsync(userId, id, cancellationToken);
        if (model is null)
        {
            return NotFound();
        }

        return View(model);
    }

    [HttpPost("artworks/{id:int}/edit")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(55_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 55_000_000)]
    public async Task<IActionResult> EditArtwork(
        int id,
        EditArtworkViewModel model,
        CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        // Reload ownership-scoped metadata so display state stays authoritative (and returns 404 for cross-artist IDs).
        var current = await _artworkService.GetArtworkForEditAsync(userId, id, cancellationToken);
        if (current is null)
        {
            return NotFound();
        }

        model.Id = current.Id;
        model.CurrentStatus = current.CurrentStatus;
        model.ExistingImages = current.ExistingImages;
        model.Categories = current.Categories;
        model.Mediums = current.Mediums;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _artworkService.UpdateArtworkAsync(userId, id, model, cancellationToken);
        if (result.NotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                result.FieldName ?? string.Empty,
                result.ErrorMessage ?? "We could not save your changes. Please try again.");
            return View(model);
        }

        var targetTab = current.CurrentStatus switch
        {
            ArtworkStatus.Sold => "sold",
            ArtworkStatus.Unavailable => "unavailable",
            ArtworkStatus.HiddenByReports => "hidden",
            _ => "available"
        };

        TempData["DashboardNotice"] = "Your artwork details have been updated.";
        return RedirectToAction(nameof(Index), new { tab = targetTab });
    }

    [HttpPost("artworks/{id:int}/status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(
        int id,
        ArtworkStatus targetStatus,
        string? returnTab = null,
        CancellationToken cancellationToken = default)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        if (targetStatus is not (ArtworkStatus.Available or ArtworkStatus.Sold or ArtworkStatus.Unavailable))
        {
            return BadRequest();
        }

        var safeTab = ArtworkService.NormalizeDashboardTab(returnTab);
        var result = await _artworkService.UpdateArtworkStatusAsync(userId, id, targetStatus, cancellationToken);
        if (result.NotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            TempData["DashboardError"] = result.ErrorMessage ?? "That change could not be completed.";
            return RedirectToAction(nameof(Index), new { tab = safeTab });
        }

        TempData["DashboardNotice"] = targetStatus switch
        {
            ArtworkStatus.Sold => "Artwork marked as sold.",
            ArtworkStatus.Unavailable => "Artwork hidden from the gallery.",
            _ => "Artwork is now visible in the gallery."
        };

        return RedirectToAction(nameof(Index), new { tab = safeTab });
    }

    [HttpPost("artworks/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteArtwork(
        int id,
        string? returnTab = null,
        CancellationToken cancellationToken = default)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        var safeTab = ArtworkService.NormalizeDashboardTab(returnTab);
        var result = await _artworkService.SoftDeleteArtworkAsync(userId, id, cancellationToken);
        if (result.NotFound)
        {
            return NotFound();
        }

        TempData["DashboardNotice"] = "Artwork has been removed from the gallery.";
        return RedirectToAction(nameof(Index), new { tab = safeTab });
    }

    private async Task PopulateUploadViewModelAsync(
        UploadArtworkViewModel model,
        string userId,
        CancellationToken cancellationToken)
    {
        var eligibility = await _artworkService.GetUploadEligibilityAsync(userId, cancellationToken);
        model.CanUpload = eligibility.CanUpload;
        model.BlockedReason = eligibility.ErrorMessage;
        model.UploadsRemainingToday = eligibility.UploadsRemainingToday;

        model.Categories = await _db.Categories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Id)
            .Select(c => new SelectListItem(c.Name, c.Id.ToString()))
            .ToListAsync(cancellationToken);

        model.Mediums = await _db.Mediums
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.Id)
            .Select(m => new SelectListItem(m.Name, m.Id.ToString()))
            .ToListAsync(cancellationToken);
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [HttpGet("inquiries")]
    public async Task<IActionResult> Inquiries(CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        var profileId = await _db.ArtistProfiles
            .Where(p => p.UserId == userId)
            .Select(p => (int?)p.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (profileId is null)
        {
            return View(Array.Empty<Inquiry>());
        }

        var inquiries = await _db.Inquiries
            .Include(i => i.Artwork)
            .Where(i => i.Artwork.ArtistId == profileId.Value)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);

        return View(inquiries);
    }
}
