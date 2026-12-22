using Numaish.Models.Enums;

namespace Numaish.ViewModels.Gallery;

public sealed class ArtworkDetailViewModel
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string MediumName { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string Dimensions { get; init; } = string.Empty;
    public int YearCreated { get; init; }
    public PriceType PriceType { get; init; }
    public decimal? Price { get; init; }
    public ArtworkStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }

    public int ArtistId { get; init; }
    public string ArtistDisplayName { get; init; } = string.Empty;
    public string ArtistCity { get; init; } = string.Empty;
    public string? ArtistProfileImageUrl { get; init; }
    public string? PublicEmail { get; init; }
    public string? WhatsAppNumber { get; init; }
    public string? InstagramUrl { get; init; }
    public string? FacebookUrl { get; init; }
    public string? TikTokUrl { get; init; }
    public string? PortfolioUrl { get; init; }

    public bool IsSold => Status == ArtworkStatus.Sold;
    public bool IsOwner { get; init; }
    public bool IsAuthenticated { get; init; }

    public IReadOnlyList<ArtworkDetailImageViewModel> Images { get; init; } = [];
    public IReadOnlyList<ArtworkCardViewModel> RelatedArtworks { get; init; } = [];

    public string FormattedPrice =>
        PriceType == PriceType.ContactForPrice || Price is null
            ? "Contact for Price"
            : $"Rs. {Price.Value:N0}";
}

public sealed class ArtworkDetailImageViewModel
{
    public int Id { get; init; }
    public string ImageUrl { get; init; } = string.Empty;
    public string ThumbUrl { get; init; } = string.Empty;
    public bool IsPrimary { get; init; }
}
