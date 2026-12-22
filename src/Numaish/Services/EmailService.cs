using System.Net;
using System.Threading.Channels;
using Numaish.Interfaces;
using Numaish.Models.Email;

namespace Numaish.Services;

public sealed class EmailService : IEmailService
{
    private readonly ChannelWriter<QueuedEmail> _writer;
    private readonly ILogger<EmailService> _logger;

    public EmailService(
        Channel<QueuedEmail> queue,
        ILogger<EmailService> logger)
    {
        _writer = queue.Writer;
        _logger = logger;
    }

    public async ValueTask QueueEmailAsync(
        QueuedEmail message,
        CancellationToken cancellationToken = default)
    {
        if (!_writer.TryWrite(message))
        {
            await _writer.WriteAsync(message, cancellationToken);
        }

        _logger.LogInformation(
            "Queued email with subject '{Subject}' for background delivery.",
            message.Subject);
    }

    public ValueTask QueueEmailConfirmationAsync(
        string toEmail,
        string fullName,
        string confirmationUrl,
        CancellationToken cancellationToken = default)
    {
        var safeName = WebUtility.HtmlEncode(fullName);
        var safeUrl = WebUtility.HtmlEncode(confirmationUrl);

        var html = BuildHtmlTemplate(
            heading: "Confirm your email address",
            bodyHtml:
                $"<p>Hello {safeName},</p>" +
                "<p>Welcome to Numaish. Please confirm your email address to activate your account. This link stays valid for 24 hours.</p>" +
                $"<p style=\"margin:24px 0;\"><a href=\"{safeUrl}\" style=\"background:#A65E48;color:#FFFFFF;text-decoration:none;padding:12px 24px;display:inline-block;border-radius:2px;\">Confirm Email</a></p>" +
                "<p style=\"color:#777267;font-size:13px;\">If you did not create a Numaish account, you can safely ignore this message.</p>");

        var text =
            $"Hello {fullName},\n\n" +
            "Welcome to Numaish. Confirm your email address within 24 hours using the link below:\n\n" +
            $"{confirmationUrl}\n\n" +
            "If you did not create a Numaish account, you can safely ignore this message.";

        return QueueEmailAsync(
            new QueuedEmail(
                toEmail,
                fullName,
                "Confirm your Numaish email",
                html,
                text),
            cancellationToken);
    }

    public ValueTask QueuePasswordResetAsync(
        string toEmail,
        string fullName,
        string resetUrl,
        CancellationToken cancellationToken = default)
    {
        var safeName = WebUtility.HtmlEncode(fullName);
        var safeUrl = WebUtility.HtmlEncode(resetUrl);

        var html = BuildHtmlTemplate(
            heading: "Reset your password",
            bodyHtml:
                $"<p>Hello {safeName},</p>" +
                "<p>We received a request to reset your Numaish password. This link stays valid for 1 hour.</p>" +
                $"<p style=\"margin:24px 0;\"><a href=\"{safeUrl}\" style=\"background:#A65E48;color:#FFFFFF;text-decoration:none;padding:12px 24px;display:inline-block;border-radius:2px;\">Choose New Password</a></p>" +
                "<p style=\"color:#777267;font-size:13px;\">If you did not ask to reset your password, you can ignore this email and your current password will stay unchanged.</p>");

        var text =
            $"Hello {fullName},\n\n" +
            "Reset your Numaish password within 1 hour using the link below:\n\n" +
            $"{resetUrl}\n\n" +
            "If you did not ask for this, ignore this message and your password will stay unchanged.";

        return QueueEmailAsync(
            new QueuedEmail(
                toEmail,
                fullName,
                "Reset your Numaish password",
                html,
                text),
            cancellationToken);
    }

    private static string BuildHtmlTemplate(string heading, string bodyHtml)
    {
        var safeHeading = WebUtility.HtmlEncode(heading);
        return
            "<!DOCTYPE html><html lang=\"en\"><body style=\"margin:0;padding:24px;background:#F6F2EA;font-family:Arial,sans-serif;color:#292824;\">" +
            "<div style=\"max-width:560px;margin:0 auto;background:#FFFFFF;border:1px solid #E6E0D6;padding:32px;\">" +
            "<p style=\"margin:0 0 18px;font-size:20px;color:#A65E48;\"><span dir=\"rtl\" lang=\"ur\">نمائش</span> | Numaish</p>" +
            $"<h1 style=\"font-size:22px;font-weight:500;margin:0 0 16px;color:#292824;\">{safeHeading}</h1>" +
            $"<div style=\"font-size:15px;line-height:1.65;\">{bodyHtml}</div>" +
            "</div></body></html>";
    }
}
