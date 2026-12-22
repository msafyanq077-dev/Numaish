using System.ComponentModel.DataAnnotations;

namespace Numaish.Models;

public class ArtistProfile
{
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [StringLength(80)]
    public string DisplayName { get; set; } = string.Empty;

    [Required]
    [StringLength(1000, MinimumLength = 30)]
    public string Bio { get; set; } = string.Empty;

    [Required]
    [StringLength(60)]
    public string City { get; set; } = string.Empty;

    [StringLength(300)]
    public string? ProfileImageUrl { get; set; }

    [StringLength(300)]
    public string? InstagramUrl { get; set; }

    [StringLength(300)]
    public string? FacebookUrl { get; set; }

    [StringLength(300)]
    public string? TikTokUrl { get; set; }

    [StringLength(300)]
    public string? PortfolioUrl { get; set; }

    [StringLength(20)]
    public string? WhatsAppNumber { get; set; }

    public bool ShowEmailPublicly { get; set; }

    public DateTime? UploadsSuspendedUntil { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser User { get; set; } = null!;

    public ICollection<Artwork> Artworks { get; set; } = new List<Artwork>();
}
