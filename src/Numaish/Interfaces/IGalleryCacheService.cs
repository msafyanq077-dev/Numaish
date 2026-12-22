namespace Numaish.Interfaces;

public sealed record CachedFilterOption(int Id, string Name);

public interface IGalleryCacheService
{
    Task<IReadOnlyList<CachedFilterOption>> GetActiveCategoriesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CachedFilterOption>> GetActiveMediumsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetDistinctCitiesAsync(CancellationToken cancellationToken = default);
    void InvalidateCities();
}
