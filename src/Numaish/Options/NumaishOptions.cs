namespace Numaish.Options;

public sealed class NumaishOptions
{
    public const string SectionName = "Numaish";

    public int MaxImagesPerArtwork { get; set; } = 5;
    public long MaxImageBytes { get; set; } = 10_485_760;
    public int MinImageSidePx { get; set; } = 600;
    public int MaxImageSidePx { get; set; } = 8_000;
    public int StoredImageMaxSidePx { get; set; } = 2_000;
    public int ThumbSidePx { get; set; } = 400;
    public int MaxUploadsPerDay { get; set; } = 10;
    public int PageSize { get; set; } = 12;

    public int ReportsToHide { get; set; } = 3;
    public int ReporterMinAccountAgeDays { get; set; } = 7;
    public int HiddenArtworksForSuspension { get; set; } = 3;
    public int SuspensionDays { get; set; } = 30;
    public int PerceptualHashMaxDistance { get; set; } = 6;

    public int InquiriesPerHour { get; set; } = 5;
    public int InquiriesPerDay { get; set; } = 20;
    public int ConfirmResendPerHour { get; set; } = 3;

    public string SupportEmail { get; set; } = "support@numaish.local";
    public List<string> BannedWords { get; set; } = new();
}
