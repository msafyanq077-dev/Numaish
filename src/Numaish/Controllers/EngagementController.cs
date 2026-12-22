using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Numaish.Data;
using Numaish.Interfaces;
using Numaish.Models;
using Numaish.Models.Email;
using Numaish.ViewModels.Engagement;

namespace Numaish.Controllers;

[AutoValidateAntiforgeryToken]
public sealed class EngagementController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailService _emailService;
    private readonly IMemoryCache _cache;

    public EngagementController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IEmailService emailService,
        IMemoryCache cache)
    {
        _db = db;
        _userManager = userManager;
        _emailService = emailService;
        _cache = cache;
    }

    [HttpPost("/artworks/{id:int}/inquire")]
    public async Task<IActionResult> SubmitInquiry(
        int id,
        InquiryCreateViewModel model,
        CancellationToken cancellationToken)
    {
        model.ArtworkId = id;

        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Please complete all inquiry fields with a valid email and message.";
            return Redirect($"/artworks/{id}");
        }

        var artwork = await _db.Artworks
            .Include(a => a.Artist)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (artwork is null)
        {
            return NotFound();
        }

        var userId = _userManager.GetUserId(User);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var cacheKey = $"inquiry:{userId ?? ip}:{id}";

        if (_cache.TryGetValue(cacheKey, out _))
        {
            TempData["Error"] = "Please wait a minute before sending another inquiry for this artwork.";
            return Redirect($"/artworks/{id}");
        }

        var inquiry = new Inquiry
        {
            ArtworkId = artwork.Id,
            SenderUserId = userId,
            VisitorName = model.VisitorName.Trim(),
            VisitorEmail = model.VisitorEmail.Trim(),
            Message = model.Message.Trim(),
            CreatedAt = DateTime.UtcNow,
            EmailSent = false
        };

        _db.Inquiries.Add(inquiry);
        await _db.SaveChangesAsync(cancellationToken);

        _cache.Set(cacheKey, true, TimeSpan.FromSeconds(60));

        var artistEmail = artwork.Artist?.User?.Email;
        if (!string.IsNullOrWhiteSpace(artistEmail))
        {
            var artistName = artwork.Artist?.DisplayName
                ?? artwork.Artist?.User?.FullName
                ?? artistEmail;

            var safeTitle = WebUtility.HtmlEncode(artwork.Title);
            var safeVisitor = WebUtility.HtmlEncode(inquiry.VisitorName);
            var safeEmail = WebUtility.HtmlEncode(inquiry.VisitorEmail);
            var safeMessage = WebUtility.HtmlEncode(inquiry.Message).Replace("\n", "<br />");

            await _emailService.QueueEmailAsync(
                new QueuedEmail(
                    ToEmail: artistEmail,
                    ToName: artistName,
                    Subject: $"New inquiry for \"{artwork.Title}\"",
                    HtmlBody: $"<p><strong>{safeVisitor}</strong> ({safeEmail}) sent an inquiry about <strong>{safeTitle}</strong>:</p><blockquote>{safeMessage}</blockquote>",
                    TextBody: $"{inquiry.VisitorName} ({inquiry.VisitorEmail}) sent an inquiry about \"{artwork.Title}\":\n\n{inquiry.Message}"),
                cancellationToken);

            inquiry.EmailSent = true;
            await _db.SaveChangesAsync(cancellationToken);
        }

        TempData["Success"] = "Your inquiry has been sent to the artist.";
        return Redirect($"/artworks/{id}");
    }

    [Authorize]
    [HttpPost("/artworks/{id:int}/report")]
    public async Task<IActionResult> ReportArtwork(
        int id,
        ReportCreateViewModel model,
        CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Please select a valid report reason.";
            return Redirect($"/artworks/{id}");
        }

        var exists = await _db.Artworks.AnyAsync(a => a.Id == id, cancellationToken);
        if (!exists)
        {
            return NotFound();
        }

        var alreadyReported = await _db.Reports
            .AnyAsync(r => r.ArtworkId == id && r.ReporterId == userId, cancellationToken);

        if (alreadyReported)
        {
            TempData["Error"] = "You have already submitted a report for this artwork.";
            return Redirect($"/artworks/{id}");
        }

        _db.Reports.Add(new Report
        {
            ArtworkId = id,
            ReporterId = userId,
            Reason = model.Reason,
            Details = string.IsNullOrWhiteSpace(model.Details) ? null : model.Details.Trim(),
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);

        TempData["Success"] = "Report submitted for review.";
        return Redirect($"/artworks/{id}");
    }

    [Authorize(Roles = "Artist")]
    [HttpPost("/dashboard/artworks/{id:int}/appeal")]
    public async Task<IActionResult> AppealArtwork(
        int id,
        string? appealNote,
        CancellationToken cancellationToken)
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
            return Forbid();
        }

        var artwork = await _db.Artworks
            .Include(a => a.Artist)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(a => a.Id == id && a.ArtistId == profileId.Value, cancellationToken);

        if (artwork is null)
        {
            return NotFound();
        }

        var artistLabel = artwork.Artist?.User?.Email
            ?? artwork.Artist?.DisplayName
            ?? userId;

        var note = string.IsNullOrWhiteSpace(appealNote)
            ? "Owner requested a moderation appeal review."
            : appealNote.Trim();

        await _emailService.QueueEmailAsync(
            new QueuedEmail(
                ToEmail: "moderation@numaish.local",
                ToName: "Numaish Moderation",
                Subject: $"Moderation appeal for artwork #{artwork.Id} (\"{artwork.Title}\")",
                HtmlBody: $"<p>Artist <strong>{WebUtility.HtmlEncode(artistLabel)}</strong> appealed artwork <strong>#{artwork.Id}</strong> ({WebUtility.HtmlEncode(artwork.Title)}).</p><p>{WebUtility.HtmlEncode(note)}</p>",
                TextBody: $"Artist {artistLabel} appealed artwork #{artwork.Id} ({artwork.Title}):\n\n{note}"),
            cancellationToken);

        TempData["Success"] = "Appeal queued for moderation review.";
        return Redirect("/dashboard");
    }
}
