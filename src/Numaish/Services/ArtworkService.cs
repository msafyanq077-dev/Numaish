using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Numaish.Data;
using Numaish.Interfaces;
using Numaish.Models;
using Numaish.Models.Enums;
using Numaish.Options;
using Numaish.Services;
using Numaish.ViewModels.Dashboard;

namespace Numaish.Services;

public sealed class ArtworkService : IArtworkService
{
    private const decimal MaxFixedPrice = 100_000_000m;

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ISpamFilter _spamFilter;
    private readonly IImageService _imageService;
    private readonly IDuplicateService _duplicateService;
    private readonly IOptions<NumaishOptions> _options;
    private readonly ILogger<ArtworkService> _logger;

    public ArtworkService(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        ISpamFilter spamFilter,
        IImageService imageService,
        IDuplicateService duplicateService,
        IOptions<NumaishOptions> options,
        ILogger<ArtworkService> logger)
    {
        _db = db;
        _userManager = userManager;
        _spamFilter = spamFilter;
        _imageService = imageService;
        _duplicateService = duplicateService;
        _options = options;
        _logger = logger;
    }

    public async Task<UploadEligibilityResult> GetUploadEligibilityAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return new UploadEligibilityResult(false, "You cannot upload yet: your account could not be found.", null, 0, 0);
        }

        if (!await _userManager.IsInRoleAsync(user, "Artist"))
        {
            return new UploadEligibilityResult(false, "You cannot upload yet: an artist account is required.", null, 0, 0);
        }

        if (!user.EmailConfirmed)
        {
            return new UploadEligibilityResult(false, "You cannot upload yet: please confirm your email address.", null, 0, 0);
        }

        var profile = await _db.ArtistProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        if (profile is null)
        {
            return new UploadEligibilityResult(false, "You cannot upload yet: please complete your artist profile.", null, 0, 0);
        }

        var linkCheck = ProfileLinkValidator.Validate(
            profile.InstagramUrl,
            profile.FacebookUrl,
            profile.TikTokUrl,
            profile.PortfolioUrl);

        if (!linkCheck.IsValid)
        {
            return new UploadEligibilityResult(
                false,
                "You cannot upload yet: please add at least one valid portfolio or social link to your profile.",
                profile,
                0,
                0);
        }

        if (profile.UploadsSuspendedUntil.HasValue && profile.UploadsSuspendedUntil.Value > DateTime.UtcNow)
        {
            var untilText = profile.UploadsSuspendedUntil.Value.ToLocalTime().ToString("d MMMM yyyy");
            return new UploadEligibilityResult(
                false,
                $"You cannot upload yet: new uploads are paused until {untilText}.",
                profile,
                0,
                0);
        }

        // Step 2: Count ALL artworks created in the last 24 hours (including soft-deleted ones).
        var cutoff = DateTime.UtcNow.AddHours(-24);
        var usedToday = await _db.Artworks
            .AsNoTracking()
            .CountAsync(a => a.ArtistId == profile.Id && a.CreatedAt >= cutoff, cancellationToken);

        var remaining = Math.Max(0, opts.MaxUploadsPerDay - usedToday);
        if (usedToday >= opts.MaxUploadsPerDay)
        {
            return new UploadEligibilityResult(
                false,
                "Daily upload limit reached. Try again later.",
                profile,
                usedToday,
                0);
        }

        return new UploadEligibilityResult(true, null, profile, usedToday, remaining);
    }

    public async Task<CreateArtworkResult> CreateArtworkAsync(
        string userId,
        UploadArtworkViewModel model,
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;

        var eligibility = await GetUploadEligibilityAsync(userId, cancellationToken);
        if (!eligibility.CanUpload || eligibility.Profile is null)
        {
            return new CreateArtworkResult(false, null, null, eligibility.ErrorMessage);
        }

        var currentYear = DateTime.UtcNow.Year;
        if (model.YearCreated < 1900 || model.YearCreated > currentYear)
        {
            return new CreateArtworkResult(
                false,
                null,
                nameof(model.YearCreated),
                $"Year created must be between 1900 and {currentYear}.");
        }

        if (!await _db.Categories.AsNoTracking().AnyAsync(c => c.Id == model.CategoryId && c.IsActive, cancellationToken))
        {
            return new CreateArtworkResult(false, null, nameof(model.CategoryId), "Please choose a valid category.");
        }

        if (!await _db.Mediums.AsNoTracking().AnyAsync(m => m.Id == model.MediumId && m.IsActive, cancellationToken))
        {
            return new CreateArtworkResult(false, null, nameof(model.MediumId), "Please choose a valid medium.");
        }

        var imageFiles = model.Images?.Where(f => f is { Length: > 0 }).ToList() ?? [];
        if (imageFiles.Count == 0)
        {
            return new CreateArtworkResult(false, null, nameof(model.Images), "Please upload at least one artwork photo.");
        }

        if (imageFiles.Count > opts.MaxImagesPerArtwork)
        {
            return new CreateArtworkResult(
                false,
                null,
                nameof(model.Images),
                $"You can upload up to {opts.MaxImagesPerArtwork} photos per artwork.");
        }

        if (!model.OriginalDeclarationAccepted)
        {
            return new CreateArtworkResult(
                false,
                null,
                nameof(model.OriginalDeclarationAccepted),
                "You must accept the original-work declaration.");
        }

        decimal? finalPrice = null;
        if (model.PriceType == PriceType.Fixed)
        {
            if (model.Price is null || model.Price <= 0m || model.Price >= MaxFixedPrice)
            {
                return new CreateArtworkResult(false, null, nameof(model.Price), "Enter a valid price.");
            }

            finalPrice = decimal.Round(model.Price.Value, 2, MidpointRounding.AwayFromZero);
        }

        var title = model.Title.Trim();
        var description = model.Description.Trim();
        if (_spamFilter.ContainsSpam(title, allowPhoneNumbers: false) ||
            _spamFilter.ContainsSpam(description, allowPhoneNumbers: false))
        {
            return new CreateArtworkResult(
                false,
                null,
                null,
                "Remove links and phone numbers from the text.");
        }

        var prepared = new List<(ValidatedArtworkImage Image, string Sha256, long DHash)>();
        var batchSha256 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var batchDHashes = new List<long>();
        var savedDiskUrls = new List<string>();

        try
        {
            foreach (var file in imageFiles)
            {
                var validation = await _imageService.ValidateArtworkImageAsync(file, cancellationToken);
                if (!validation.Succeeded || validation.Image is null)
                {
                    return new CreateArtworkResult(false, null, nameof(model.Images), validation.ErrorMessage);
                }

                var validated = validation.Image;

                var sha256 = _duplicateService.ComputeSha256(validated.RawBytes);
                if (!batchSha256.Add(sha256) || await _duplicateService.ExactHashExistsAsync(sha256, cancellationToken))
                {
                    validated.Dispose();
                    return new CreateArtworkResult(
                        false,
                        null,
                        nameof(model.Images),
                        "This image has already been uploaded.");
                }

                var dHash = _duplicateService.ComputeDHash(validated.OrientedImage);
                if (batchDHashes.Any(existing => _duplicateService.IsNearDuplicate(dHash, existing)) ||
                    await _duplicateService.NearDuplicateExistsAsync(dHash, cancellationToken))
                {
                    validated.Dispose();
                    return new CreateArtworkResult(
                        false,
                        null,
                        nameof(model.Images),
                        "This image looks too similar to an existing artwork.");
                }

                batchDHashes.Add(dHash);
                prepared.Add((validated, sha256, dHash));
            }

            var now = DateTime.UtcNow;
            var primaryIndex = Math.Clamp(model.PrimaryImageIndex, 0, prepared.Count - 1);

            var artwork = new Artwork
            {
                ArtistId = eligibility.Profile.Id,
                Title = title,
                Description = description,
                CategoryId = model.CategoryId,
                MediumId = model.MediumId,
                City = model.City.Trim(),
                Dimensions = model.Dimensions.Trim(),
                YearCreated = model.YearCreated,
                PriceType = model.PriceType,
                Price = finalPrice,
                Status = ArtworkStatus.Available,
                ReportCount = 0,
                OriginalDeclarationAccepted = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            for (var i = 0; i < prepared.Count; i++)
            {
                var saved = await _imageService.SaveArtworkImageAsync(prepared[i].Image.OrientedImage, cancellationToken);
                savedDiskUrls.Add(saved.ImageUrl);
                savedDiskUrls.Add(saved.ThumbUrl);

                artwork.Images.Add(new ArtworkImage
                {
                    ImageUrl = saved.ImageUrl,
                    ThumbUrl = saved.ThumbUrl,
                    IsPrimary = i == primaryIndex,
                    SortOrder = i,
                    Sha256 = prepared[i].Sha256,
                    PerceptualHash = prepared[i].DHash,
                    Width = saved.Width,
                    Height = saved.Height
                });
            }

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                _db.Artworks.Add(artwork);
                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                _logger.LogInformation(
                    "Artist {ArtistId} uploaded artwork {ArtworkId} with {ImageCount} image(s).",
                    eligibility.Profile.Id,
                    artwork.Id,
                    prepared.Count);

                return new CreateArtworkResult(true, artwork.Id, null, null);
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync(cancellationToken);
                _imageService.DeleteArtworkImages(savedDiskUrls);
                _logger.LogWarning(ex, "Database rejected artwork upload due to duplicate constraint.");
                return new CreateArtworkResult(
                    false,
                    null,
                    nameof(model.Images),
                    "This image has already been uploaded.");
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                _imageService.DeleteArtworkImages(savedDiskUrls);
                throw;
            }
        }
        finally
        {
            foreach (var item in prepared)
            {
                item.Image.Dispose();
            }
        }
    }

    public async Task<DashboardViewModel> GetDashboardAsync(
        string userId,
        string? tab,
        int page,
        CancellationToken cancellationToken = default)
    {
        var activeTab = NormalizeDashboardTab(tab);
        var pageSize = Math.Max(1, _options.Value.PageSize);
        var safePage = Math.Max(1, page);

        var profile = await _db.ArtistProfiles
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => new { p.Id, p.UploadsSuspendedUntil })
            .FirstOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            return new DashboardViewModel
            {
                ActiveTab = activeTab,
                Page = 1,
                PageSize = pageSize
            };
        }

        // Single grouped query for artwork status counts (no N+1).
        var statusCounts = await _db.Artworks
            .AsNoTracking()
            .Where(a => a.ArtistId == profile.Id && a.Status != ArtworkStatus.Deleted)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var availableCount = statusCounts.FirstOrDefault(x => x.Status == ArtworkStatus.Available)?.Count ?? 0;
        var soldCount = statusCounts.FirstOrDefault(x => x.Status == ArtworkStatus.Sold)?.Count ?? 0;
        var unavailableCount = statusCounts.FirstOrDefault(x => x.Status == ArtworkStatus.Unavailable)?.Count ?? 0;
        var hiddenCount = statusCounts.FirstOrDefault(x => x.Status == ArtworkStatus.HiddenByReports)?.Count ?? 0;

        var inquiriesCount = await _db.Inquiries
            .AsNoTracking()
            .CountAsync(i => i.Artwork.ArtistId == profile.Id, cancellationToken);

        var model = new DashboardViewModel
        {
            ActiveTab = activeTab,
            Page = safePage,
            PageSize = pageSize,
            AvailableCount = availableCount,
            SoldCount = soldCount,
            UnavailableCount = unavailableCount,
            HiddenCount = hiddenCount,
            InquiriesCount = inquiriesCount,
            UploadsSuspendedUntil = profile.UploadsSuspendedUntil
        };

        if (activeTab == "inquiries")
        {
            model.TotalItems = inquiriesCount;
            if (safePage > model.TotalPages)
            {
                model.Page = model.TotalPages;
            }

            model.Inquiries = await _db.Inquiries
                .AsNoTracking()
                .Where(i => i.Artwork.ArtistId == profile.Id)
                .OrderByDescending(i => i.CreatedAt)
                .Skip((model.Page - 1) * pageSize)
                .Take(pageSize)
                .Select(i => new DashboardInquiryItemViewModel
                {
                    Id = i.Id,
                    ArtworkId = i.ArtworkId,
                    ArtworkTitle = i.Artwork.Title,
                    VisitorName = i.VisitorName,
                    VisitorEmail = i.VisitorEmail,
                    Message = i.Message,
                    CreatedAt = i.CreatedAt,
                    EmailSent = i.EmailSent
                })
                .ToListAsync(cancellationToken);

            return model;
        }

        var targetStatus = activeTab switch
        {
            "sold" => ArtworkStatus.Sold,
            "unavailable" => ArtworkStatus.Unavailable,
            "hidden" => ArtworkStatus.HiddenByReports,
            _ => ArtworkStatus.Available
        };

        model.TotalItems = targetStatus switch
        {
            ArtworkStatus.Sold => soldCount,
            ArtworkStatus.Unavailable => unavailableCount,
            ArtworkStatus.HiddenByReports => hiddenCount,
            _ => availableCount
        };

        if (safePage > model.TotalPages)
        {
            model.Page = model.TotalPages;
        }

        var rawItems = await _db.Artworks
            .AsNoTracking()
            .Where(a => a.ArtistId == profile.Id && a.Status == targetStatus)
            .OrderByDescending(a => a.UpdatedAt)
            .ThenByDescending(a => a.Id)
            .Skip((model.Page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new
            {
                a.Id,
                a.Title,
                CategoryName = a.Category.Name,
                MediumName = a.Medium.Name,
                a.City,
                ThumbUrl = a.Images
                    .OrderByDescending(i => i.IsPrimary)
                    .ThenBy(i => i.SortOrder)
                    .Select(i => i.ThumbUrl)
                    .FirstOrDefault(),
                a.PriceType,
                a.Price,
                a.Status,
                a.ReportCount,
                a.CreatedAt,
                a.UpdatedAt,
                Reasons = targetStatus == ArtworkStatus.HiddenByReports
                    ? a.Reports.Select(r => r.Reason).Distinct().ToList()
                    : new List<ReportReason>()
            })
            .ToListAsync(cancellationToken);

        model.Artworks = rawItems.Select(a => new DashboardArtworkItemViewModel
        {
            Id = a.Id,
            Title = a.Title,
            CategoryName = a.CategoryName,
            MediumName = a.MediumName,
            City = a.City,
            ThumbUrl = a.ThumbUrl,
            PriceType = a.PriceType,
            Price = a.Price,
            Status = a.Status,
            ReportCount = a.ReportCount,
            CreatedAt = a.CreatedAt,
            UpdatedAt = a.UpdatedAt,
            ReportReasons = a.Reasons.Select(FormatReportReason).ToList()
        }).ToList();

        return model;
    }

    public async Task<EditArtworkViewModel?> GetArtworkForEditAsync(
        string userId,
        int artworkId,
        CancellationToken cancellationToken = default)
    {
        var artwork = await _db.Artworks
            .AsNoTracking()
            .Where(a => a.Id == artworkId && a.Artist.UserId == userId && a.Status != ArtworkStatus.Deleted)
            .Select(a => new
            {
                a.Id,
                a.Title,
                a.Description,
                a.CategoryId,
                a.MediumId,
                a.City,
                a.Dimensions,
                a.YearCreated,
                a.PriceType,
                a.Price,
                a.Status,
                Images = a.Images
                    .OrderBy(i => i.SortOrder)
                    .ThenBy(i => i.Id)
                    .Select(i => new ExistingArtworkImageViewModel
                    {
                        Id = i.Id,
                        ThumbUrl = i.ThumbUrl,
                        IsPrimary = i.IsPrimary,
                        SortOrder = i.SortOrder
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (artwork is null)
        {
            return null;
        }

        var (categories, mediums) = await LoadLookupItemsAsync(cancellationToken);

        return new EditArtworkViewModel
        {
            Id = artwork.Id,
            Title = artwork.Title,
            Description = artwork.Description,
            CategoryId = artwork.CategoryId,
            MediumId = artwork.MediumId,
            City = artwork.City,
            Dimensions = artwork.Dimensions,
            YearCreated = artwork.YearCreated,
            PriceType = artwork.PriceType,
            Price = artwork.Price,
            CurrentStatus = artwork.Status,
            ExistingImages = artwork.Images,
            PrimaryImageId = artwork.Images.FirstOrDefault(i => i.IsPrimary)?.Id
                ?? artwork.Images.FirstOrDefault()?.Id,
            Categories = categories,
            Mediums = mediums
        };
    }

    public async Task<ArtworkOperationResult> UpdateArtworkAsync(
        string userId,
        int artworkId,
        EditArtworkViewModel model,
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;

        var artwork = await _db.Artworks
            .Include(a => a.Artist)
            .Include(a => a.Images)
            .FirstOrDefaultAsync(
                a => a.Id == artworkId && a.Artist.UserId == userId && a.Status != ArtworkStatus.Deleted,
                cancellationToken);

        if (artwork is null)
        {
            return ArtworkOperationResult.Missing();
        }

        // Edit NEVER modifies Status (cannot restore HiddenByReports to Available/Sold/Unavailable).
        var currentYear = DateTime.UtcNow.Year;
        if (model.YearCreated < 1900 || model.YearCreated > currentYear)
        {
            return ArtworkOperationResult.Fail(
                $"Year created must be between 1900 and {currentYear}.",
                nameof(model.YearCreated));
        }

        if (!await _db.Categories.AsNoTracking().AnyAsync(c => c.Id == model.CategoryId && c.IsActive, cancellationToken))
        {
            return ArtworkOperationResult.Fail("Please choose a valid category.", nameof(model.CategoryId));
        }

        if (!await _db.Mediums.AsNoTracking().AnyAsync(m => m.Id == model.MediumId && m.IsActive, cancellationToken))
        {
            return ArtworkOperationResult.Fail("Please choose a valid medium.", nameof(model.MediumId));
        }

        decimal? finalPrice = null;
        if (model.PriceType == PriceType.Fixed)
        {
            if (model.Price is null || model.Price <= 0m || model.Price >= MaxFixedPrice)
            {
                return ArtworkOperationResult.Fail("Enter a valid price.", nameof(model.Price));
            }

            finalPrice = decimal.Round(model.Price.Value, 2, MidpointRounding.AwayFromZero);
        }

        var title = model.Title.Trim();
        var description = model.Description.Trim();
        if (_spamFilter.ContainsSpam(title, allowPhoneNumbers: false) ||
            _spamFilter.ContainsSpam(description, allowPhoneNumbers: false))
        {
            return ArtworkOperationResult.Fail("Remove links and phone numbers from the text.");
        }

        // Filter removal IDs strictly to images owned by this artwork (no cross-artwork removal).
        var removeIds = (model.RemoveImageIds ?? []).Distinct().ToHashSet();
        var imagesToRemove = artwork.Images.Where(i => removeIds.Contains(i.Id)).ToList();
        var remainingImages = artwork.Images.Where(i => !removeIds.Contains(i.Id)).ToList();
        var newFiles = model.NewImages?.Where(f => f is { Length: > 0 }).ToList() ?? [];

        var finalCount = remainingImages.Count + newFiles.Count;
        if (finalCount == 0)
        {
            return ArtworkOperationResult.Fail(
                "Each artwork must keep at least one photo.",
                nameof(model.NewImages));
        }

        if (finalCount > opts.MaxImagesPerArtwork)
        {
            return ArtworkOperationResult.Fail(
                $"You can keep up to {opts.MaxImagesPerArtwork} photos per artwork.",
                nameof(model.NewImages));
        }

        var preparedNew = new List<(ValidatedArtworkImage Image, string Sha256, long DHash)>();
        var batchSha256 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var batchDHashes = new List<long>();
        var savedDiskUrls = new List<string>();
        var removedDiskUrls = imagesToRemove
            .SelectMany(i => new[] { i.ImageUrl, i.ThumbUrl })
            .ToList();

        try
        {
            foreach (var file in newFiles)
            {
                var validation = await _imageService.ValidateArtworkImageAsync(file, cancellationToken);
                if (!validation.Succeeded || validation.Image is null)
                {
                    return ArtworkOperationResult.Fail(
                        validation.ErrorMessage ?? "Unsupported or corrupted image.",
                        nameof(model.NewImages));
                }

                var validated = validation.Image;

                var sha256 = _duplicateService.ComputeSha256(validated.RawBytes);
                if (!batchSha256.Add(sha256) || await _duplicateService.ExactHashExistsAsync(sha256, cancellationToken))
                {
                    validated.Dispose();
                    return ArtworkOperationResult.Fail("This image has already been uploaded.", nameof(model.NewImages));
                }

                var dHash = _duplicateService.ComputeDHash(validated.OrientedImage);
                if (batchDHashes.Any(existing => _duplicateService.IsNearDuplicate(dHash, existing)) ||
                    await _duplicateService.NearDuplicateExistsAsync(dHash, cancellationToken))
                {
                    validated.Dispose();
                    return ArtworkOperationResult.Fail(
                        "This image looks too similar to an existing artwork.",
                        nameof(model.NewImages));
                }

                batchDHashes.Add(dHash);
                preparedNew.Add((validated, sha256, dHash));
            }

            var addedEntities = new List<ArtworkImage>();
            var nextOrder = remainingImages.Count > 0 ? remainingImages.Max(i => i.SortOrder) + 1 : 0;

            foreach (var item in preparedNew)
            {
                var saved = await _imageService.SaveArtworkImageAsync(item.Image.OrientedImage, cancellationToken);
                savedDiskUrls.Add(saved.ImageUrl);
                savedDiskUrls.Add(saved.ThumbUrl);

                addedEntities.Add(new ArtworkImage
                {
                    ArtworkId = artwork.Id,
                    ImageUrl = saved.ImageUrl,
                    ThumbUrl = saved.ThumbUrl,
                    IsPrimary = false,
                    SortOrder = nextOrder++,
                    Sha256 = item.Sha256,
                    PerceptualHash = item.DHash,
                    Width = saved.Width,
                    Height = saved.Height
                });
            }

            artwork.Title = title;
            artwork.Description = description;
            artwork.CategoryId = model.CategoryId;
            artwork.MediumId = model.MediumId;
            artwork.City = model.City.Trim();
            artwork.Dimensions = model.Dimensions.Trim();
            artwork.YearCreated = model.YearCreated;
            artwork.PriceType = model.PriceType;
            artwork.Price = finalPrice;
            artwork.UpdatedAt = DateTime.UtcNow;

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                if (imagesToRemove.Count > 0)
                {
                    _db.ArtworkImages.RemoveRange(imagesToRemove);
                }

                if (addedEntities.Count > 0)
                {
                    _db.ArtworkImages.AddRange(addedEntities);
                }

                // Assign exactly one primary cover photo.
                foreach (var img in remainingImages)
                {
                    img.IsPrimary = false;
                }

                if (model.PrimaryNewImageIndex.HasValue &&
                    model.PrimaryNewImageIndex.Value >= 0 &&
                    model.PrimaryNewImageIndex.Value < addedEntities.Count)
                {
                    addedEntities[model.PrimaryNewImageIndex.Value].IsPrimary = true;
                }
                else
                {
                    var chosenExisting = remainingImages.FirstOrDefault(i => i.Id == model.PrimaryImageId)
                        ?? remainingImages.OrderBy(i => i.SortOrder).FirstOrDefault();

                    if (chosenExisting is not null)
                    {
                        chosenExisting.IsPrimary = true;
                    }
                    else if (addedEntities.Count > 0)
                    {
                        addedEntities[0].IsPrimary = true;
                    }
                }

                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync(cancellationToken);
                _imageService.DeleteArtworkImages(savedDiskUrls);
                _logger.LogWarning(ex, "Database rejected artwork update due to duplicate constraint.");
                return ArtworkOperationResult.Fail("This image has already been uploaded.", nameof(model.NewImages));
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                _imageService.DeleteArtworkImages(savedDiskUrls);
                throw;
            }

            if (removedDiskUrls.Count > 0)
            {
                _imageService.DeleteArtworkImages(removedDiskUrls);
            }

            return ArtworkOperationResult.Ok();
        }
        finally
        {
            foreach (var item in preparedNew)
            {
                item.Image.Dispose();
            }
        }
    }

    public async Task<ArtworkOperationResult> UpdateArtworkStatusAsync(
        string userId,
        int artworkId,
        ArtworkStatus targetStatus,
        CancellationToken cancellationToken = default)
    {
        if (targetStatus is not (ArtworkStatus.Available or ArtworkStatus.Sold or ArtworkStatus.Unavailable))
        {
            return ArtworkOperationResult.Fail("That status change is not allowed.");
        }

        var artwork = await _db.Artworks
            .FirstOrDefaultAsync(
                a => a.Id == artworkId && a.Artist.UserId == userId && a.Status != ArtworkStatus.Deleted,
                cancellationToken);

        if (artwork is null)
        {
            return ArtworkOperationResult.Missing();
        }

        // Hidden artworks cannot be restored to Available/Sold/Unavailable by the artist.
        if (artwork.Status == ArtworkStatus.HiddenByReports)
        {
            return ArtworkOperationResult.Fail(
                "Paused artworks cannot be restored from the dashboard.");
        }

        artwork.Status = targetStatus;
        artwork.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return ArtworkOperationResult.Ok();
    }

    public async Task<ArtworkOperationResult> SoftDeleteArtworkAsync(
        string userId,
        int artworkId,
        CancellationToken cancellationToken = default)
    {
        var artwork = await _db.Artworks
            .Include(a => a.Images)
            .FirstOrDefaultAsync(
                a => a.Id == artworkId && a.Artist.UserId == userId && a.Status != ArtworkStatus.Deleted,
                cancellationToken);

        if (artwork is null)
        {
            return ArtworkOperationResult.Missing();
        }

        var diskUrls = artwork.Images
            .SelectMany(i => new[] { i.ImageUrl, i.ThumbUrl })
            .ToList();

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            artwork.Status = ArtworkStatus.Deleted;
            artwork.DeletedAt = now;
            artwork.UpdatedAt = now;

            // Purge duplicate hashes so the removed photo can be re-uploaded later if desired.
            // Artwork row itself is retained so the 24-hour 10-upload cap cannot be bypassed.
            foreach (var image in artwork.Images)
            {
                image.Sha256 = null;
                image.PerceptualHash = null;
            }

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        _imageService.DeleteArtworkImages(diskUrls);
        return ArtworkOperationResult.Ok();
    }

    public static string NormalizeDashboardTab(string? tab)
    {
        var normalized = tab?.Trim().ToLowerInvariant();
        return normalized is "available" or "sold" or "unavailable" or "hidden" or "inquiries"
            ? normalized
            : "available";
    }

    private async Task<(IReadOnlyList<SelectListItem> Categories, IReadOnlyList<SelectListItem> Mediums)>
        LoadLookupItemsAsync(CancellationToken cancellationToken)
    {
        var categories = await _db.Categories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Id)
            .Select(c => new SelectListItem(c.Name, c.Id.ToString()))
            .ToListAsync(cancellationToken);

        var mediums = await _db.Mediums
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.Id)
            .Select(m => new SelectListItem(m.Name, m.Id.ToString()))
            .ToListAsync(cancellationToken);

        return (categories, mediums);
    }

    private static string FormatReportReason(ReportReason reason) => reason switch
    {
        ReportReason.CopiedOrStolen => "Copied or stolen artwork",
        ReportReason.MisleadingInfo => "Misleading information",
        ReportReason.OffensiveOrInappropriate => "Inappropriate content",
        ReportReason.Spam => "Spam listing",
        ReportReason.FakeArtistProfile => "Fake artist profile",
        ReportReason.ExcessiveWatermark => "Excessive watermark",
        _ => "Community report"
    };
}
