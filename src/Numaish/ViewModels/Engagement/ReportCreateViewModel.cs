using System.ComponentModel.DataAnnotations;
using Numaish.Models.Enums;

namespace Numaish.ViewModels.Engagement;

public sealed class ReportCreateViewModel
{
    [Required]
    public int ArtworkId { get; set; }

    [Required]
    public ReportReason Reason { get; set; }

    [StringLength(500)]
    public string? Details { get; set; }
}
