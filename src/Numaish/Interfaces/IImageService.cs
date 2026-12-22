using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Numaish.Interfaces;

public sealed record ProfileImageResult(
    bool Succeeded,
    string? PublicUrl,
    string? ErrorMessage);

public sealed record ValidatedArtworkImage(
    byte[] RawBytes,
    Image<Rgba32> OrientedImage,
    int Width,
    int Height) : IDisposable
{
    public void Dispose() => OrientedImage.Dispose();
}

public sealed record ArtworkImageValidationResult(
    bool Succeeded,
    ValidatedArtworkImage? Image,
    string? ErrorMessage);

public sealed record SavedArtworkImageResult(
    string ImageUrl,
    string ThumbUrl,
    int Width,
    int Height);

public interface IImageService
{
    Task<ProfileImageResult> SaveProfileImageAsync(
        IFormFile file,
        CancellationToken cancellationToken = default);

    void DeleteProfileImage(string? publicUrl);

    Task<ArtworkImageValidationResult> ValidateArtworkImageAsync(
        IFormFile file,
        CancellationToken cancellationToken = default);

    Task<SavedArtworkImageResult> SaveArtworkImageAsync(
        Image<Rgba32> orientedImage,
        CancellationToken cancellationToken = default);

    void DeleteArtworkImages(IEnumerable<string> publicUrls);
}
