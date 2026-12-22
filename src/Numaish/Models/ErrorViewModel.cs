namespace Numaish.Models;

public class ErrorViewModel
{
    public int StatusCode { get; set; } = StatusCodes.Status500InternalServerError;
    public string Title { get; set; } = "Something went wrong";
    public string Message { get; set; } = "An unexpected error occurred while processing your request.";
    public string? RequestId { get; set; }

    public bool ShowRequestId =>
        StatusCode >= 500 && !string.IsNullOrEmpty(RequestId);
}
