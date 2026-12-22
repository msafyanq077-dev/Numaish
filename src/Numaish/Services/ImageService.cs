using Microsoft.Extensions.Options;
using Numaish.Interfaces;
using Numaish.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Numaish.Services;

public sealed class ImageService : IImageService
{
    private const int ProfileSizePx = 400;
    private const string ProfilesRelativePrefix = "/uploads/profiles/";
    private const string ArtworksRelativePrefix = "/uploads/artworks/";

    private const string UnsupportedImageMessage = "Unsupported or corrupted image.";
    private const string TooLargeImageMessage = "Image is larger than 10 MB.";
    private const string InvalidDimensionsMessage = "Image dimensions must be between 600 px and 8000 px.";

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private readonly IWebHostEnvironment _env;
    private readonly IOptions<NumaishOptions> _options;
    private readonly ILogger<ImageService> _logger;

    public ImageService(
        IWebHostEnvironment env,
        IOptions<NumaishOptions> options,
        ILogger<ImageService> logger)
    {
        _env = env;
        _options = options;
        _logger = logger;
    }

    public async Task<ProfileImageResult> SaveProfileImageAsync(
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            return new ProfileImageResult(false, null, "Please choose a JPG, PNG, or WebP photo.");
        }

        var maxBytes = _options.Value.MaxImageBytes;
        if (file.Length <= 0 || file.Length > maxBytes)
        {
            return new ProfileImageResult(false, null, "Photo must be smaller than 10 MB.");
        }

        try
        {
            await using var input = file.OpenReadStream();
            using var image = await Image.LoadAsync(input, cancellationToken);

            StripMetadata(image);

            image.Mutate(ctx => ctx
                .AutoOrient()
                .Resize(new ResizeOptions
                {
                    Size = new Size(ProfileSizePx, ProfileSizePx),
                    Mode = ResizeMode.Crop,
                    Position = AnchorPositionMode.Center
                }));

            var folder = EnsureDirectory("profiles");
            var fileName = $"{Guid.NewGuid():N}.jpg";
            var fullPath = Path.Combine(folder, fileName);

            await image.SaveAsJpegAsync(fullPath, new JpegEncoder { Quality = 88 }, cancellationToken);

            return new ProfileImageResult(true, $"{ProfilesRelativePrefix}{fileName}", null);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or ImageFormatException)
        {
            _logger.LogWarning("Rejected invalid or corrupted profile photo upload.");
            return new ProfileImageResult(false, null, "This image could not be opened. Please try another JPG, PNG, or WebP photo.");
        }
    }

    public void DeleteProfileImage(string? publicUrl) =>
        DeleteSafeFile(publicUrl, ProfilesRelativePrefix, "profiles");

    public async Task<ArtworkImageValidationResult> ValidateArtworkImageAsync(
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;

        // Step 7a: Extension check + magic-byte signature sniff before buffering large payloads.
        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext) || file.Length <= 0)
        {
            return new ArtworkImageValidationResult(false, null, UnsupportedImageMessage);
        }

        await using var headerStream = file.OpenReadStream();
        var header = new byte[12];
        var headerRead = await headerStream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        if (!MatchesImageSignature(ext, header.AsSpan(0, headerRead)))
        {
            return new ArtworkImageValidationResult(false, null, UnsupportedImageMessage);
        }

        // Step 8: File size check (<= 10 MB) before reading full file into memory.
        if (file.Length > opts.MaxImageBytes)
        {
            return new ArtworkImageValidationResult(false, null, TooLargeImageMessage);
        }

        var rawBytes = new byte[file.Length];
        await using (var fullStream = file.OpenReadStream())
        {
            var offset = 0;
            while (offset < rawBytes.Length)
            {
                var read = await fullStream.ReadAsync(rawBytes.AsMemory(offset, rawBytes.Length - offset), cancellationToken);
                if (read == 0)
                {
                    break;
                }

                offset += read;
            }

            if (offset != rawBytes.Length)
            {
                return new ArtworkImageValidationResult(false, null, UnsupportedImageMessage);
            }
        }

        // Step 7b: Full ImageSharp decode.
        Image<Rgba32> decoded;
        try
        {
            decoded = Image.Load<Rgba32>(rawBytes);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or ImageFormatException)
        {
            _logger.LogWarning("Rejected corrupted or disguised artwork image upload.");
            return new ArtworkImageValidationResult(false, null, UnsupportedImageMessage);
        }

        decoded.Mutate(ctx => ctx.AutoOrient());
        StripMetadata(decoded);

        // Step 9: Dimensions check (shorter side >= 600 px and longer side <= 8000 px).
        var shorter = Math.Min(decoded.Width, decoded.Height);
        var longer = Math.Max(decoded.Width, decoded.Height);
        if (shorter < opts.MinImageSidePx || longer > opts.MaxImageSidePx)
        {
            decoded.Dispose();
            return new ArtworkImageValidationResult(false, null, InvalidDimensionsMessage);
        }

        return new ArtworkImageValidationResult(
            true,
            new ValidatedArtworkImage(rawBytes, decoded, decoded.Width, decoded.Height),
            null);
    }

    public async Task<SavedArtworkImageResult> SaveArtworkImageAsync(
        Image<Rgba32> orientedImage,
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;
        var folder = EnsureDirectory("artworks");
        var id = Guid.NewGuid().ToString("N");

        var mainFileName = $"{id}.jpg";
        var thumbFileName = $"{id}_thumb.jpg";
        var mainPath = Path.Combine(folder, mainFileName);
        var thumbPath = Path.Combine(folder, thumbFileName);

        int storedWidth;
        int storedHeight;

        using (var mainImage = orientedImage.Clone())
        {
            StripMetadata(mainImage);

            if (Math.Max(mainImage.Width, mainImage.Height) > opts.StoredImageMaxSidePx)
            {
                mainImage.Mutate(ctx => ctx.Resize(new ResizeOptions
                {
                    Size = new Size(opts.StoredImageMaxSidePx, opts.StoredImageMaxSidePx),
                    Mode = ResizeMode.Max
                }));
            }

            storedWidth = mainImage.Width;
            storedHeight = mainImage.Height;
            await mainImage.SaveAsJpegAsync(mainPath, new JpegEncoder { Quality = 86 }, cancellationToken);
        }

        using (var thumbImage = orientedImage.Clone())
        {
            StripMetadata(thumbImage);

            if (Math.Max(thumbImage.Width, thumbImage.Height) > opts.ThumbSidePx)
            {
                thumbImage.Mutate(ctx => ctx.Resize(new ResizeOptions
                {
                    Size = new Size(opts.ThumbSidePx, opts.ThumbSidePx),
                    Mode = ResizeMode.Max
                }));
            }

            await thumbImage.SaveAsJpegAsync(thumbPath, new JpegEncoder { Quality = 82 }, cancellationToken);
        }

        return new SavedArtworkImageResult(
            $"{ArtworksRelativePrefix}{mainFileName}",
            $"{ArtworksRelativePrefix}{thumbFileName}",
            storedWidth,
            storedHeight);
    }

    public void DeleteArtworkImages(IEnumerable<string> publicUrls)
    {
        foreach (var url in publicUrls)
        {
            DeleteSafeFile(url, ArtworksRelativePrefix, "artworks");
        }
    }

    private string EnsureDirectory(string subfolder)
    {
        var folder = Path.Combine(_env.WebRootPath, "uploads", subfolder);
        Directory.CreateDirectory(folder);
        return folder;
    }

    private void DeleteSafeFile(string? publicUrl, string expectedPrefix, string subfolder)
    {
        if (string.IsNullOrWhiteSpace(publicUrl) ||
            !publicUrl.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var safeFileName = Path.GetFileName(publicUrl);
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            return;
        }

        var folder = Path.GetFullPath(Path.Combine(_env.WebRootPath, "uploads", subfolder));
        var targetPath = Path.GetFullPath(Path.Combine(folder, safeFileName));

        if (!targetPath.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            return;
        }

        if (File.Exists(targetPath))
        {
            File.Delete(targetPath);
        }
    }

    private static void StripMetadata(Image image)
    {
        image.Metadata.ExifProfile = null;
        image.Metadata.IptcProfile = null;
        image.Metadata.XmpProfile = null;
    }

    private static bool MatchesImageSignature(string ext, ReadOnlySpan<byte> header)
    {
        var normalized = ext.ToLowerInvariant();
        if (normalized is ".jpg" or ".jpeg")
        {
            return header.Length >= 3 &&
                   header[0] == 0xFF &&
                   header[1] == 0xD8 &&
                   header[2] == 0xFF;
        }

        if (normalized == ".png")
        {
            return header.Length >= 8 &&
                   header[0] == 0x89 &&
                   header[1] == 0x50 &&
                   header[2] == 0x4E &&
                   header[3] == 0x47 &&
                   header[4] == 0x0D &&
                   header[5] == 0x0A &&
                   header[6] == 0x1A &&
                   header[7] == 0x0A;
        }

        if (normalized == ".webp")
        {
            return header.Length >= 12 &&
                   header[0] == (byte)'R' &&
                   header[1] == (byte)'I' &&
                   header[2] == (byte)'F' &&
                   header[3] == (byte)'F' &&
                   header[8] == (byte)'W' &&
                   header[9] == (byte)'E' &&
                   header[10] == (byte)'B' &&
                   header[11] == (byte)'P';
        }

        return false;
    }
}
