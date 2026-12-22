using System.ComponentModel.DataAnnotations;

namespace Numaish.Models;

public class Inquiry
{
    public int Id { get; set; }

    public int ArtworkId { get; set; }

    public string? SenderUserId { get; set; }

    [Required]
    [StringLength(100)]
    public string VisitorName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string VisitorEmail { get; set; } = string.Empty;

    [Required]
    [StringLength(1500)]
    public string Message { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool EmailSent { get; set; }

    public Artwork Artwork { get; set; } = null!;

    public ApplicationUser? SenderUser { get; set; }
}
