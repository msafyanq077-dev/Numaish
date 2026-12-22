namespace Numaish.Options;

public sealed class EmailSettings
{
    public const string SectionName = "EmailSettings";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public string FromEmail { get; set; } = "noreply@numaish.local";
    public string FromName { get; set; } = "Numaish";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
