using System.ComponentModel.DataAnnotations;

namespace Numaish.ViewModels.Dashboard;

public sealed class EditArtistProfileViewModel
{
    [Required(ErrorMessage = "Please enter your public artist name.")]
    [StringLength(80, ErrorMessage = "Display name must be 80 characters or fewer.")]
    [Display(Name = "Artist Display Name")]
    public string DisplayName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please tell visitors a little about yourself and your work.")]
    [StringLength(1000, MinimumLength = 30, ErrorMessage = "Bio must be between 30 and 1,000 characters.")]
    [Display(Name = "Short Bio")]
    public string Bio { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your city.")]
    [StringLength(60, ErrorMessage = "City must be 60 characters or fewer.")]
    [Display(Name = "City")]
    public string City { get; set; } = string.Empty;

    [StringLength(300)]
    [Display(Name = "Instagram Link")]
    public string? InstagramUrl { get; set; }

    [StringLength(300)]
    [Display(Name = "Facebook Link")]
    public string? FacebookUrl { get; set; }

    [StringLength(300)]
    [Display(Name = "TikTok Link")]
    public string? TikTokUrl { get; set; }

    [StringLength(300)]
    [Display(Name = "Personal Portfolio Website")]
    public string? PortfolioUrl { get; set; }

    [StringLength(20, ErrorMessage = "WhatsApp number must be 20 characters or fewer.")]
    [Display(Name = "WhatsApp Number (Optional)")]
    public string? WhatsAppNumber { get; set; }

    [Display(Name = "Show my email address on my public artist page")]
    public bool ShowEmailPublicly { get; set; }

    public string? CurrentProfileImageUrl { get; set; }

    [Display(Name = "Upload New Photo (Optional)")]
    public IFormFile? ProfileImage { get; set; }

    [Display(Name = "Remove current profile photo")]
    public bool RemoveProfileImage { get; set; }

    public DateTime? UploadsSuspendedUntil { get; set; }
}
