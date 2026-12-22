using Numaish.Models.Enums;

namespace Numaish.ViewModels.Gallery;

public sealed class ArtworkCardViewModel
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public int ArtistId { get; init; }
    public string ArtistName { get; init; } = string.Empty;
    public string MediumName { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string? ThumbUrl { get; init; }
    public PriceType PriceType { get; init; }
    public decimal? Price { get; init; }
    public ArtworkStatus Status { get; init; }

    public bool IsSold => Status == ArtworkStatus.Sold;

    public string FormattedPrice =>
        PriceType == PriceType.ContactForPrice || Price is null
            ? "Contact for Price"
            : $"Rs. {Price.Value:N0}";
}
