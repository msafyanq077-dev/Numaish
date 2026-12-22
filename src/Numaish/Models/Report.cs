using System.ComponentModel.DataAnnotations;
using Numaish.Models.Enums;

namespace Numaish.Models;

public class Report
{
    public int Id { get; set; }

    public int ArtworkId { get; set; }

    [Required]
    public string ReporterId { get; set; } = string.Empty;

    public ReportReason Reason { get; set; }

    [StringLength(500)]
    public string? Details { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Artwork Artwork { get; set; } = null!;

    public ApplicationUser Reporter { get; set; } = null!;
}
