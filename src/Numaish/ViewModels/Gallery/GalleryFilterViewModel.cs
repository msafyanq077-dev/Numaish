using Numaish.Interfaces;

namespace Numaish.ViewModels.Gallery;

public sealed class GalleryFilterViewModel
{
    public string? Query { get; init; }
    public int? CategoryId { get; init; }
    public int? MediumId { get; init; }
    public string? City { get; init; }
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }
    public bool PriceOnRequest { get; init; }
    public string Sort { get; init; } = "newest";

    public IReadOnlyList<CachedFilterOption> Categories { get; init; } = [];
    public IReadOnlyList<CachedFilterOption> Mediums { get; init; } = [];
    public IReadOnlyList<string> Cities { get; init; } = [];

    public bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(Query) ||
        CategoryId.HasValue ||
        MediumId.HasValue ||
        !string.IsNullOrWhiteSpace(City) ||
        MinPrice.HasValue ||
        MaxPrice.HasValue ||
        PriceOnRequest;
}
