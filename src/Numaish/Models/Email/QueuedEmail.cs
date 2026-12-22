namespace Numaish.Models.Email;

public sealed record QueuedEmail(
    string ToEmail,
    string ToName,
    string Subject,
    string HtmlBody,
    string TextBody,
    string? ReplyToEmail = null,
    string? ReplyToName = null);
