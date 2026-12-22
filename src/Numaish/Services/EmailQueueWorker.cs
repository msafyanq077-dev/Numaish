using System.Threading.Channels;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Numaish.Models.Email;
using Numaish.Options;

namespace Numaish.Services;

public sealed class EmailQueueWorker : BackgroundService
{
    private readonly ChannelReader<QueuedEmail> _reader;
    private readonly IOptions<EmailSettings> _settings;
    private readonly ILogger<EmailQueueWorker> _logger;

    public EmailQueueWorker(
        Channel<QueuedEmail> queue,
        IOptions<EmailSettings> settings,
        ILogger<EmailQueueWorker> logger)
    {
        _reader = queue.Reader;
        _settings = settings;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var queued in _reader.ReadAllAsync(stoppingToken))
        {
            await SendSafelyAsync(queued, stoppingToken);
        }
    }

    private async Task SendSafelyAsync(QueuedEmail queued, CancellationToken cancellationToken)
    {
        var config = _settings.Value;

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(config.FromName, config.FromEmail));
            message.To.Add(new MailboxAddress(queued.ToName, queued.ToEmail));
            message.Subject = queued.Subject;

            if (!string.IsNullOrWhiteSpace(queued.ReplyToEmail))
            {
                message.ReplyTo.Add(new MailboxAddress(
                    queued.ReplyToName ?? queued.ReplyToEmail,
                    queued.ReplyToEmail));
            }

            var body = new BodyBuilder
            {
                HtmlBody = queued.HtmlBody,
                TextBody = queued.TextBody
            };
            message.Body = body.ToMessageBody();

            using var client = new SmtpClient();

            var secureOption = config.Port switch
            {
                465 => SecureSocketOptions.SslOnConnect,
                587 => SecureSocketOptions.StartTls,
                _ => string.IsNullOrWhiteSpace(config.Username)
                    ? SecureSocketOptions.None
                    : SecureSocketOptions.StartTlsWhenAvailable
            };

            await client.ConnectAsync(config.Host, config.Port, secureOption, cancellationToken);

            if (!string.IsNullOrWhiteSpace(config.Username))
            {
                await client.AuthenticateAsync(config.Username, config.Password, cancellationToken);
            }

            var request = new SmtpSendRequest(message);
            await client.SendAsync(request, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            _logger.LogInformation(
                "Delivered email '{Subject}' via SMTP {Host}:{Port}.",
                queued.Subject,
                config.Host,
                config.Port);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Application is shutting down gracefully.
        }
        catch (Exception ex)
        {
            // Intentionally never logs recipient addresses, email bodies, tokens, or SMTP passwords.
            _logger.LogWarning(
                ex,
                "Failed to deliver email '{Subject}' via SMTP {Host}:{Port}.",
                queued.Subject,
                config.Host,
                config.Port);
        }
    }
}
