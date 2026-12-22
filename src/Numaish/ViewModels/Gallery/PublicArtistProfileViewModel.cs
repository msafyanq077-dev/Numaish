namespace Numaish.ViewModels.Gallery;

public sealed class PublicArtistProfileViewModel
{
    public int Id { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public string Bio { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string? ProfileImageUrl { get; init; }
    public string? PublicEmail { get; init; }
    public string? WhatsAppNumber { get; init; }
    public string? InstagramUrl { get; init; }
    public string? FacebookUrl { get; init; }
    public string? TikTokUrl { get; init; }
    public string? PortfolioUrl { get; init; }
    public DateTime JoinedAt { get; init; }

    public IReadOnlyList<ArtworkCardViewModel> Artworks { get; init; } = [];

    public static bool IsSafeHttpsUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url) &&
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
}
