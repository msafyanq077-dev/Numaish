using System.ComponentModel.DataAnnotations;

namespace Numaish.Models;

public class ArtworkImage
{
    public int Id { get; set; }

    public int ArtworkId { get; set; }

    [Required]
    [StringLength(300)]
    public string ImageUrl { get; set; } = string.Empty;

    [Required]
    [StringLength(300)]
    public string ThumbUrl { get; set; } = string.Empty;

    public bool IsPrimary { get; set; }

    public int SortOrder { get; set; }

    [StringLength(64)]
    public string? Sha256 { get; set; }

    public long? PerceptualHash { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public Artwork Artwork { get; set; } = null!;
}
