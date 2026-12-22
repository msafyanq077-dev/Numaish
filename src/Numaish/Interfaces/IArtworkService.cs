using Numaish.Models;
using Numaish.Models.Enums;
using Numaish.ViewModels.Dashboard;

namespace Numaish.Interfaces;

public sealed record UploadEligibilityResult(
    bool CanUpload,
    string? ErrorMessage,
    ArtistProfile? Profile,
    int UploadsUsedLast24Hours,
    int UploadsRemainingToday);

public sealed record CreateArtworkResult(
    bool Succeeded,
    int? ArtworkId,
    string? FieldName,
    string? ErrorMessage);

public sealed record ArtworkOperationResult(
    bool Succeeded,
    bool NotFound,
    string? FieldName,
    string? ErrorMessage)
{
    public static ArtworkOperationResult Ok() => new(true, false, null, null);
    public static ArtworkOperationResult Missing() => new(false, true, null, null);
    public static ArtworkOperationResult Fail(string errorMessage, string? fieldName = null) =>
        new(false, false, fieldName, errorMessage);
}

public interface IArtworkService
{
    Task<UploadEligibilityResult> GetUploadEligibilityAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task<CreateArtworkResult> CreateArtworkAsync(
        string userId,
        UploadArtworkViewModel model,
        CancellationToken cancellationToken = default);

    Task<DashboardViewModel> GetDashboardAsync(
        string userId,
        string? tab,
        int page,
        CancellationToken cancellationToken = default);

    Task<EditArtworkViewModel?> GetArtworkForEditAsync(
        string userId,
        int artworkId,
        CancellationToken cancellationToken = default);

    Task<ArtworkOperationResult> UpdateArtworkAsync(
        string userId,
        int artworkId,
        EditArtworkViewModel model,
        CancellationToken cancellationToken = default);

    Task<ArtworkOperationResult> UpdateArtworkStatusAsync(
        string userId,
        int artworkId,
        ArtworkStatus targetStatus,
        CancellationToken cancellationToken = default);

    Task<ArtworkOperationResult> SoftDeleteArtworkAsync(
        string userId,
        int artworkId,
        CancellationToken cancellationToken = default);
}
