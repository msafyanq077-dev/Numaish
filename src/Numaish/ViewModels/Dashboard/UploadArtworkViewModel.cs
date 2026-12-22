using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Numaish.Models.Enums;

namespace Numaish.ViewModels.Dashboard;

public sealed class UploadArtworkViewModel
{
    [Required(ErrorMessage = "Please enter a title for your artwork.")]
    [StringLength(120, ErrorMessage = "Title must be 120 characters or fewer.")]
    [Display(Name = "Title")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please describe your artwork.")]
    [StringLength(2000, MinimumLength = 20, ErrorMessage = "Description must be between 20 and 2,000 characters.")]
    [Display(Name = "Description")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please choose a category.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please choose a category.")]
    [Display(Name = "Category")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Please choose a medium.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please choose a medium.")]
    [Display(Name = "Medium")]
    public int MediumId { get; set; }

    [Required(ErrorMessage = "Please enter the city where the artwork is located.")]
    [StringLength(60, ErrorMessage = "City must be 60 characters or fewer.")]
    [Display(Name = "City")]
    public string City { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter the artwork dimensions.")]
    [StringLength(50, ErrorMessage = "Dimensions must be 50 characters or fewer.")]
    [Display(Name = "Dimensions")]
    public string Dimensions { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter the year created.")]
    [Range(1900, 9999, ErrorMessage = "Please enter a valid year.")]
    [Display(Name = "Year Created")]
    public int YearCreated { get; set; } = DateTime.UtcNow.Year;

    [Display(Name = "Pricing")]
    public PriceType PriceType { get; set; } = PriceType.Fixed;

    [Display(Name = "Price (PKR)")]
    public decimal? Price { get; set; }

    [Display(Name = "I confirm this is my original artwork and I have the right to exhibit it.")]
    public bool OriginalDeclarationAccepted { get; set; }

    [Display(Name = "Artwork Photos (1 to 5 images)")]
    public List<IFormFile> Images { get; set; } = [];

    [Display(Name = "Main Cover Photo")]
    public int PrimaryImageIndex { get; set; }

    public IReadOnlyList<SelectListItem> Categories { get; set; } = [];
    public IReadOnlyList<SelectListItem> Mediums { get; set; } = [];
    public bool CanUpload { get; set; } = true;
    public string? BlockedReason { get; set; }
    public int UploadsRemainingToday { get; set; } = 10;
}
