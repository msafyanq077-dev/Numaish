using System.Numerics;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Numaish.Data;
using Numaish.Interfaces;
using Numaish.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Numaish.Services;

public sealed class DuplicateService : IDuplicateService
{
    private readonly ApplicationDbContext _db;
    private readonly IOptions<NumaishOptions> _options;

    public DuplicateService(
        ApplicationDbContext db,
        IOptions<NumaishOptions> options)
    {
        _db = db;
        _options = options;
    }

    public string ComputeSha256(ReadOnlySpan<byte> rawBytes)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(rawBytes, hash);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public long ComputeDHash(Image<Rgba32> orientedImage)
    {
        using var resized = orientedImage.CloneAs<L8>();
        resized.Mutate(ctx => ctx.Resize(new ResizeOptions
        {
            Size = new Size(9, 8),
            Mode = ResizeMode.Stretch,
            Sampler = KnownResamplers.Bicubic
        }));

        ulong hash = 0;
        var bit = 0;

        resized.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < 8; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < 8; x++)
                {
                    if (row[x].PackedValue > row[x + 1].PackedValue)
                    {
                        hash |= 1UL << bit;
                    }

                    bit++;
                }
            }
        });

        return unchecked((long)hash);
    }

    public int HammingDistance(long hashA, long hashB) =>
        BitOperations.PopCount(unchecked((ulong)hashA) ^ unchecked((ulong)hashB));

    public bool IsNearDuplicate(long hashA, long hashB) =>
        HammingDistance(hashA, hashB) <= _options.Value.PerceptualHashMaxDistance;

    public Task<bool> ExactHashExistsAsync(string sha256, CancellationToken cancellationToken = default) =>
        _db.ArtworkImages
            .AsNoTracking()
            .AnyAsync(i => i.Sha256 == sha256, cancellationToken);

    public async Task<bool> NearDuplicateExistsAsync(long perceptualHash, CancellationToken cancellationToken = default)
    {
        var maxDistance = _options.Value.PerceptualHashMaxDistance;
        var existingHashes = await _db.ArtworkImages
            .AsNoTracking()
            .Where(i => i.PerceptualHash != null)
            .Select(i => i.PerceptualHash!.Value)
            .ToListAsync(cancellationToken);

        foreach (var existing in existingHashes)
        {
            if (HammingDistance(perceptualHash, existing) <= maxDistance)
            {
                return true;
            }
        }

        return false;
    }
}
