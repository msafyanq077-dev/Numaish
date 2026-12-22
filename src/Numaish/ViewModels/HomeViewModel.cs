using Numaish.ViewModels.Gallery;

namespace Numaish.ViewModels;

public sealed class HomeViewModel
{
    public IReadOnlyList<HomeCategoryItemViewModel> Categories { get; init; } = [];
    public IReadOnlyList<ArtworkCardViewModel> LatestArtworks { get; init; } = [];
    public IReadOnlyList<HomeArtistItemViewModel> FeaturedArtists { get; init; } = [];
}

public sealed class HomeCategoryItemViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int ArtworkCount { get; init; }
}

public sealed class HomeArtistItemViewModel
{
    public int Id { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string? ProfileImageUrl { get; init; }
    public int AvailableWorkCount { get; init; }
}
