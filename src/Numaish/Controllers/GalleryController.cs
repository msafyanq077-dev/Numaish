using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Numaish.Data;
using Numaish.Interfaces;
using Numaish.Models.Enums;
using Numaish.ViewModels.Gallery;

namespace Numaish.Controllers;

public sealed class GalleryController : Controller
{
    private const string RecentlyViewedSessionKey = "numaish_recently_viewed";
    private const int MaxRecentlyViewed = 6;
    private readonly ApplicationDbContext _db;

    public GalleryController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet("/gallery")]
    public async Task<IActionResult> Index(
        string? query,
        int? categoryId,
        int? mediumId,
        string? city,
        decimal? minPrice,
        decimal? maxPrice,
        bool priceOnRequest = false,
        string sort = "newest",
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        const int pageSize = 12;

        var artworksQuery = _db.Artworks
            .AsNoTracking()
            .Where(a => a.Status == ArtworkStatus.Available || a.Status == ArtworkStatus.Sold);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToLower();
            artworksQuery = artworksQuery.Where(a =>
                a.Title.ToLower().Contains(term) ||
                a.Description.ToLower().Contains(term) ||
                a.Artist.DisplayName.ToLower().Contains(term));
        }

        if (categoryId.HasValue)
            artworksQuery = artworksQuery.Where(a => a.CategoryId == categoryId.Value);

        if (mediumId.HasValue)
            artworksQuery = artworksQuery.Where(a => a.MediumId == mediumId.Value);

        if (!string.IsNullOrWhiteSpace(city))
            artworksQuery = artworksQuery.Where(a => a.City == city.Trim());

        if (priceOnRequest)
        {
            artworksQuery = artworksQuery.Where(a => a.PriceType == PriceType.ContactForPrice);
        }
        else
        {
            if (minPrice.HasValue)
                artworksQuery = artworksQuery.Where(a => a.PriceType == PriceType.Fixed && a.Price >= minPrice.Value);

            if (maxPrice.HasValue)
                artworksQuery = artworksQuery.Where(a => a.PriceType == PriceType.Fixed && a.Price <= maxPrice.Value);
        }

        artworksQuery = sort switch
        {
            "price_asc" => artworksQuery.OrderBy(a => a.PriceType == PriceType.ContactForPrice ? 1 : 0).ThenBy(a => a.Price),
            "price_desc" => artworksQuery.OrderBy(a => a.PriceType == PriceType.ContactForPrice ? 1 : 0).ThenByDescending(a => a.Price),
            _ => artworksQuery.OrderByDescending(a => a.CreatedAt)
        };

        var totalItems = await artworksQuery.CountAsync(cancellationToken);

        var items = await artworksQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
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
                Price = a.Price,
                Status = a.Status
            })
            .ToListAsync(cancellationToken);

        ViewBag.Filters = new GalleryFilterViewModel
        {
            Query = query,
            CategoryId = categoryId,
            MediumId = mediumId,
            City = city,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            PriceOnRequest = priceOnRequest,
            Sort = sort,
            Categories = await _db.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new CachedFilterOption(c.Id, c.Name))
                .ToListAsync(cancellationToken),
            Mediums = await _db.Mediums
                .AsNoTracking()
                .Where(m => m.IsActive)
                .OrderBy(m => m.Name)
                .Select(m => new CachedFilterOption(m.Id, m.Name))
                .ToListAsync(cancellationToken),
            Cities = await _db.Artworks
                .AsNoTracking()
                .Where(a => a.Status == ArtworkStatus.Available || a.Status == ArtworkStatus.Sold)
                .Select(a => a.City)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync(cancellationToken)
        };

        var model = new GalleryIndexViewModel
        {
            Query = query,
            CategoryId = categoryId,
            MediumId = mediumId,
            City = city,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            PriceOnRequest = priceOnRequest,
            Sort = sort,
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            Artworks = items
        };

        return View(model);
    }

    [HttpGet("/artworks/{id:int}")]
    public async Task<IActionResult> Detail(int id, CancellationToken cancellationToken)
    {
        var currentUserId = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        var isAuthenticated = User.Identity?.IsAuthenticated ?? false;

        var artwork = await _db.Artworks
            .AsNoTracking()
            .Where(a => a.Id == id && (a.Status == ArtworkStatus.Available || a.Status == ArtworkStatus.Sold))
            .Select(a => new ArtworkDetailViewModel
            {
                Id = a.Id,
                Title = a.Title,
                Description = a.Description,
                CategoryName = a.Category.Name,
                MediumName = a.Medium.Name,
                City = a.City,
                Dimensions = a.Dimensions,
                YearCreated = a.YearCreated,
                PriceType = a.PriceType,
                Price = a.Price,
                Status = a.Status,
                CreatedAt = a.CreatedAt,
                ArtistId = a.ArtistId,
                ArtistDisplayName = a.Artist.DisplayName,
                ArtistCity = a.Artist.City,
                ArtistProfileImageUrl = a.Artist.ProfileImageUrl,
                WhatsAppNumber = a.Artist.WhatsAppNumber,
                InstagramUrl = a.Artist.InstagramUrl,
                FacebookUrl = a.Artist.FacebookUrl,
                TikTokUrl = a.Artist.TikTokUrl,
                PortfolioUrl = a.Artist.PortfolioUrl,
                IsOwner = currentUserId != null && currentUserId == a.Artist.UserId,
                IsAuthenticated = isAuthenticated,
                Images = a.Images
                    .OrderByDescending(i => i.IsPrimary)
                    .ThenBy(i => i.SortOrder)
                    .Select(i => new ArtworkDetailImageViewModel
                    {
                        Id = i.Id,
                        ImageUrl = i.ImageUrl,
                        ThumbUrl = i.ThumbUrl,
                        IsPrimary = i.IsPrimary
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (artwork is null)
            return NotFound();

        TrackRecentlyViewed(id);

        return View(artwork);
    }

    [HttpGet("/artists/{id:int}")]
    public async Task<IActionResult> Artist(int id, CancellationToken cancellationToken)
    {
        var artist = await _db.ArtistProfiles
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new PublicArtistProfileViewModel
            {
                Id = p.Id,
                DisplayName = p.DisplayName,
                Bio = p.Bio,
                City = p.City,
                ProfileImageUrl = p.ProfileImageUrl,
                WhatsAppNumber = p.WhatsAppNumber,
                InstagramUrl = p.InstagramUrl,
                FacebookUrl = p.FacebookUrl,
                TikTokUrl = p.TikTokUrl,
                PortfolioUrl = p.PortfolioUrl,
                JoinedAt = p.CreatedAt,
                Artworks = p.Artworks
                    .Where(a => a.Status == ArtworkStatus.Available || a.Status == ArtworkStatus.Sold)
                    .OrderByDescending(a => a.CreatedAt)
                    .Select(a => new ArtworkCardViewModel
                    {
                        Id = a.Id,
                        Title = a.Title,
                        ArtistId = a.ArtistId,
                        ArtistName = p.DisplayName,
                        MediumName = a.Medium.Name,
                        City = a.City,
                        ThumbUrl = a.Images
                            .OrderByDescending(i => i.IsPrimary)
                            .ThenBy(i => i.SortOrder)
                            .Select(i => i.ThumbUrl)
                            .FirstOrDefault(),
                        PriceType = a.PriceType,
                        Price = a.Price,
                        Status = a.Status
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (artist is null)
            return NotFound();

        return View(artist);
    }

    private void TrackRecentlyViewed(int artworkId)
    {
        try
        {
            var raw = HttpContext.Session.GetString(RecentlyViewedSessionKey);
            var ids = string.IsNullOrEmpty(raw)
                ? new List<int>()
                : JsonSerializer.Deserialize<List<int>>(raw) ?? new List<int>();

            ids.Remove(artworkId);
            ids.Insert(0, artworkId);
            if (ids.Count > MaxRecentlyViewed)
                ids = ids.Take(MaxRecentlyViewed).ToList();

            HttpContext.Session.SetString(RecentlyViewedSessionKey, JsonSerializer.Serialize(ids));
        }
        catch (InvalidOperationException)
        {
        }
    }
}
