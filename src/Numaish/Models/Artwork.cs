using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Numaish.Models.Enums;

namespace Numaish.Models;

public class Artwork
{
    public int Id { get; set; }

    public int ArtistId { get; set; }

    [Required]
    [StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(2000, MinimumLength = 20)]
    public string Description { get; set; } = string.Empty;

    public int CategoryId { get; set; }

    public int MediumId { get; set; }

    [Required]
    [StringLength(60)]
    public string City { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string Dimensions { get; set; } = string.Empty;

    [Range(1900, 9999)]
    public int YearCreated { get; set; }

    public PriceType PriceType { get; set; } = PriceType.Fixed;

    [Column(TypeName = "decimal(12,2)")]
    public decimal? Price { get; set; }

    public ArtworkStatus Status { get; set; } = ArtworkStatus.Available;

    public int ReportCount { get; set; }

    public bool OriginalDeclarationAccepted { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? DeletedAt { get; set; }

    public ArtistProfile Artist { get; set; } = null!;

    public Category Category { get; set; } = null!;

    public Medium Medium { get; set; } = null!;

    public ICollection<ArtworkImage> Images { get; set; } = new List<ArtworkImage>();

    public ICollection<Report> Reports { get; set; } = new List<Report>();

    public ICollection<Inquiry> Inquiries { get; set; } = new List<Inquiry>();
}
