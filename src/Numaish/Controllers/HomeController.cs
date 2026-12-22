using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Numaish.Data;
using Numaish.Models;
using Numaish.Models.Enums;
using Numaish.ViewModels;
using Numaish.ViewModels.Gallery;

namespace Numaish.Controllers;

public sealed class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<HomeController> _logger;

    public HomeController(ApplicationDbContext db, ILogger<HomeController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpGet("/")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var categories = await _db.Categories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Id)
            .Select(c => new HomeCategoryItemViewModel
            {
                Id = c.Id,
                Name = c.Name,
                ArtworkCount = c.Artworks.Count(a => a.Status == ArtworkStatus.Available)
            })
            .ToListAsync(cancellationToken);

        var latestArtworks = await _db.Artworks
            .AsNoTracking()
            .Where(a => a.Status == ArtworkStatus.Available)
            .OrderByDescending(a => a.CreatedAt)
            .Take(8)
            .Select(a => new ArtworkCardViewModel
            {
                Id = a.Id,
                Title = a.Title,
                ArtistId = a.ArtistId,
                ArtistName = a.Artist.DisplayName,
                MediumName = a.Medium.Name,
                City = a.City,
                ThumbUrl = a.Images
                    .OrderByDescending(i => i.IsPrimary)
                    .ThenBy(i => i.SortOrder)
                    .Select(i => i.ThumbUrl)
                    .FirstOrDefault(),
                PriceType = a.PriceType,
                Price = a.Price
            })
            .ToListAsync(cancellationToken);

        var featuredArtists = await _db.ArtistProfiles
            .AsNoTracking()
            .Where(p => p.Artworks.Any(a => a.Status == ArtworkStatus.Available))
            .OrderByDescending(p => p.Artworks.Count(a => a.Status == ArtworkStatus.Available))
            .ThenBy(p => p.DisplayName)
            .Take(4)
            .Select(p => new HomeArtistItemViewModel
            {
                Id = p.Id,
                DisplayName = p.DisplayName,
                City = p.City,
                ProfileImageUrl = p.ProfileImageUrl,
                AvailableWorkCount = p.Artworks.Count(a => a.Status == ArtworkStatus.Available)
            })
            .ToListAsync(cancellationToken);

        var model = new HomeViewModel
        {
            Categories = categories,
            LatestArtworks = latestArtworks,
            FeaturedArtists = featuredArtists
        };

        return View(model);
    }

    [Route("/error/{statusCode:int?}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? statusCode = null)
    {
        var code = statusCode ?? Response.StatusCode;
        if (code < 400)
        {
            code = StatusCodes.Status500InternalServerError;
        }

        Response.StatusCode = code;

        var (title, message) = code switch
        {
            StatusCodes.Status400BadRequest => (
                "We could not submit that form",
                "Your page session expired or the form was incomplete. Please go back, refresh, and try again."),
            StatusCodes.Status403Forbidden => (
                "Access restricted",
                "You do not have permission to view this page."),
            StatusCodes.Status404NotFound => (
                "Page not found",
                "The gallery page or artwork you are looking for could not be found."),
            StatusCodes.Status429TooManyRequests => (
                "Too many requests",
                "Please wait a moment before trying again."),
            _ => (
                "Something went wrong",
                "We could not load this page right now. Please try again in a moment.")
        };

        if (code >= 500)
        {
            _logger.LogWarning(
                "Error page rendered for status {StatusCode} (TraceId: {TraceId})",
                code,
                Activity.Current?.Id ?? HttpContext.TraceIdentifier);
        }

        var model = new ErrorViewModel
        {
            StatusCode = code,
            Title = title,
            Message = message,
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        };

        return View(model);
    }
}
