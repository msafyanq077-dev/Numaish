using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Numaish.Data;
using Numaish.Interfaces;
using Numaish.Models.Enums;

namespace Numaish.Services;

public sealed class GalleryCacheService : IGalleryCacheService
{
    private const string CategoriesKey = "numaish:gallery:categories";
    private const string MediumsKey = "numaish:gallery:mediums";
    private const string CitiesKey = "numaish:gallery:cities";
    private static readonly TimeSpan SlidingDuration = TimeSpan.FromMinutes(10);

    private readonly IMemoryCache _cache;
    private readonly ApplicationDbContext _db;

    public GalleryCacheService(IMemoryCache cache, ApplicationDbContext db)
    {
        _cache = cache;
        _db = db;
    }

    public async Task<IReadOnlyList<CachedFilterOption>> GetActiveCategoriesAsync(
        CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(CategoriesKey, out IReadOnlyList<CachedFilterOption>? cached) && cached is not null)
        {
            return cached;
        }

        var items = await _db.Categories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Id)
            .Select(c => new CachedFilterOption(c.Id, c.Name))
            .ToListAsync(cancellationToken);

        _cache.Set(CategoriesKey, (IReadOnlyList<CachedFilterOption>)items, new MemoryCacheEntryOptions
        {
            SlidingExpiration = SlidingDuration
        });

        return items;
    }

    public async Task<IReadOnlyList<CachedFilterOption>> GetActiveMediumsAsync(
        CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(MediumsKey, out IReadOnlyList<CachedFilterOption>? cached) && cached is not null)
        {
            return cached;
        }

        var items = await _db.Mediums
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.Id)
            .Select(m => new CachedFilterOption(m.Id, m.Name))
            .ToListAsync(cancellationToken);

        _cache.Set(MediumsKey, (IReadOnlyList<CachedFilterOption>)items, new MemoryCacheEntryOptions
        {
            SlidingExpiration = SlidingDuration
        });

        return items;
    }

    public async Task<IReadOnlyList<string>> GetDistinctCitiesAsync(
        CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(CitiesKey, out IReadOnlyList<string>? cached) && cached is not null)
        {
            return cached;
        }

        var cities = await _db.Artworks
            .AsNoTracking()
            .Where(a => a.Status == ArtworkStatus.Available || a.Status == ArtworkStatus.Sold)
            .Select(a => a.City)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync(cancellationToken);

        _cache.Set(CitiesKey, (IReadOnlyList<string>)cities, new MemoryCacheEntryOptions
        {
            SlidingExpiration = SlidingDuration
        });

        return cities;
    }

    public void InvalidateCities() => _cache.Remove(CitiesKey);
}
