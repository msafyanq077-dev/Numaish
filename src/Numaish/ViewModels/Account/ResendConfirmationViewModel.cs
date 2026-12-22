using System.ComponentModel.DataAnnotations;

namespace Numaish.ViewModels.Account;

public sealed class ResendConfirmationViewModel
{
    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;
}
