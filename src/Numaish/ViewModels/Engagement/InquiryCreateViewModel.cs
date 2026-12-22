using System.ComponentModel.DataAnnotations;

namespace Numaish.ViewModels.Engagement;

public sealed class InquiryCreateViewModel
{
    [Required]
    public int ArtworkId { get; set; }

    [Required, StringLength(100)]
    public string VisitorName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(256)]
    public string VisitorEmail { get; set; } = string.Empty;

    [Required, StringLength(1500, MinimumLength = 10)]
    public string Message { get; set; } = string.Empty;
}
