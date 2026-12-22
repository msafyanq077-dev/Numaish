namespace Numaish.ViewModels.Gallery;

public sealed class GalleryIndexViewModel
{
    public string? Query { get; init; }
    public int? CategoryId { get; init; }
    public int? MediumId { get; init; }
    public string? City { get; init; }
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }
    public bool PriceOnRequest { get; init; }
    public string Sort { get; init; } = "newest";

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 12;
    public int TotalItems { get; init; }
    public int TotalPages => TotalItems <= 0 ? 1 : (int)Math.Ceiling((double)TotalItems / PageSize);

    public IReadOnlyList<ArtworkCardViewModel> Artworks { get; init; } = [];
}
