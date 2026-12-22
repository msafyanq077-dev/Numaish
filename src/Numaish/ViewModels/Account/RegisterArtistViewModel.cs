using System.ComponentModel.DataAnnotations;

namespace Numaish.ViewModels.Account;

public sealed class RegisterArtistViewModel
{
    [Required(ErrorMessage = "Please enter your full name.")]
    [StringLength(100, ErrorMessage = "Name must be 100 characters or fewer.")]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(256)]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please choose a password.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long.")]
    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your password.")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please choose your public artist name.")]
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

    [Display(Name = "Profile Photo (Optional)")]
    public IFormFile? ProfileImage { get; set; }
}
