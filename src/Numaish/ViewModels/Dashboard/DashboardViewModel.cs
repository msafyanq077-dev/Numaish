using Numaish.Models.Enums;

namespace Numaish.ViewModels.Dashboard;

public sealed class DashboardViewModel
{
    public string ActiveTab { get; set; } = "available";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
    public int TotalItems { get; set; }
    public int TotalPages => TotalItems <= 0 ? 1 : (int)Math.Ceiling((double)TotalItems / PageSize);

    public int AvailableCount { get; set; }
    public int SoldCount { get; set; }
    public int UnavailableCount { get; set; }
    public int HiddenCount { get; set; }
    public int InquiriesCount { get; set; }

    public IReadOnlyList<DashboardArtworkItemViewModel> Artworks { get; set; } = [];
    public IReadOnlyList<DashboardInquiryItemViewModel> Inquiries { get; set; } = [];
    public DateTime? UploadsSuspendedUntil { get; set; }
}

public sealed class DashboardArtworkItemViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string MediumName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string? ThumbUrl { get; set; }
    public PriceType PriceType { get; set; }
    public decimal? Price { get; set; }
    public ArtworkStatus Status { get; set; }
    public int ReportCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public IReadOnlyList<string> ReportReasons { get; set; } = [];

    public string FormattedPrice =>
        PriceType == PriceType.ContactForPrice || Price is null
            ? "Contact for Price"
            : $"Rs. {Price.Value:N0}";
}

public sealed class DashboardInquiryItemViewModel
{
    public int Id { get; set; }
    public int ArtworkId { get; set; }
    public string ArtworkTitle { get; set; } = string.Empty;
    public string VisitorName { get; set; } = string.Empty;
    public string VisitorEmail { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool EmailSent { get; set; }
}
