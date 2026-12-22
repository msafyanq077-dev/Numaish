using Numaish.Models.Email;

namespace Numaish.Interfaces;

public interface IEmailService
{
    ValueTask QueueEmailAsync(QueuedEmail message, CancellationToken cancellationToken = default);

    ValueTask QueueEmailConfirmationAsync(
        string toEmail,
        string fullName,
        string confirmationUrl,
        CancellationToken cancellationToken = default);

    ValueTask QueuePasswordResetAsync(
        string toEmail,
        string fullName,
        string resetUrl,
        CancellationToken cancellationToken = default);
}
