using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Numaish.Interfaces;

public interface IDuplicateService
{
    string ComputeSha256(ReadOnlySpan<byte> rawBytes);

    long ComputeDHash(Image<Rgba32> orientedImage);

    int HammingDistance(long hashA, long hashB);

    Task<bool> ExactHashExistsAsync(string sha256, CancellationToken cancellationToken = default);

    Task<bool> NearDuplicateExistsAsync(long perceptualHash, CancellationToken cancellationToken = default);

    bool IsNearDuplicate(long hashA, long hashB);
}
