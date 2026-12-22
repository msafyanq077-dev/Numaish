namespace Numaish.Services;

public sealed record ProfileLinkValidationResult(
    Dictionary<string, string> FieldErrors,
    string? SummaryError)
{
    public bool IsValid => FieldErrors.Count == 0 && SummaryError is null;
}

public static class ProfileLinkValidator
{
    private static readonly string[] InstagramDomains = ["instagram.com"];
    private static readonly string[] FacebookDomains = ["facebook.com", "fb.com"];
    private static readonly string[] TikTokDomains = ["tiktok.com"];

    private static readonly HashSet<string> ShortenerDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        "bit.ly", "tinyurl.com", "t.co", "goo.gl", "ow.ly", "is.gd",
        "buff.ly", "rb.gy", "shorturl.at", "cutt.ly", "tiny.cc",
        "rebrand.ly", "bl.ink", "lnkd.in"
    };

    private static readonly string[] SocialDomains =
    [
        "instagram.com", "facebook.com", "fb.com", "tiktok.com",
        "x.com", "twitter.com", "youtube.com", "youtu.be",
        "linkedin.com", "snapchat.com", "wa.me", "t.me",
        "pinterest.com", "threads.net"
    ];

    public static ProfileLinkValidationResult Validate(
        string? instagramUrl,
        string? facebookUrl,
        string? tikTokUrl,
        string? portfolioUrl)
    {
        var errors = new Dictionary<string, string>();
        var validCount = 0;

        if (!string.IsNullOrWhiteSpace(instagramUrl))
        {
            if (ValidateAllowedDomain(instagramUrl, InstagramDomains, out var error))
            {
                validCount++;
            }
            else
            {
                errors["InstagramUrl"] = error!;
            }
        }

        if (!string.IsNullOrWhiteSpace(facebookUrl))
        {
            if (ValidateAllowedDomain(facebookUrl, FacebookDomains, out var error))
            {
                validCount++;
            }
            else
            {
                errors["FacebookUrl"] = error!;
            }
        }

        if (!string.IsNullOrWhiteSpace(tikTokUrl))
        {
            if (ValidateAllowedDomain(tikTokUrl, TikTokDomains, out var error))
            {
                validCount++;
            }
            else
            {
                errors["TikTokUrl"] = error!;
            }
        }

        if (!string.IsNullOrWhiteSpace(portfolioUrl))
        {
            if (ValidatePortfolio(portfolioUrl, out var error))
            {
                validCount++;
            }
            else
            {
                errors["PortfolioUrl"] = error!;
            }
        }

        var hasAnyInput =
            !string.IsNullOrWhiteSpace(instagramUrl) ||
            !string.IsNullOrWhiteSpace(facebookUrl) ||
            !string.IsNullOrWhiteSpace(tikTokUrl) ||
            !string.IsNullOrWhiteSpace(portfolioUrl);

        string? summaryError = null;
        if (!hasAnyInput || (validCount == 0 && errors.Count == 0))
        {
            summaryError = "Please provide at least one Instagram, Facebook, TikTok, or personal portfolio link.";
        }

        return new ProfileLinkValidationResult(errors, summaryError);
    }

    private static bool ValidateAllowedDomain(
        string rawUrl,
        string[] allowedDomains,
        out string? error)
    {
        if (!TryParseHttpsUri(rawUrl, out var uri))
        {
            error = "Please enter a complete web link starting with https://.";
            return false;
        }

        var host = uri.Host.ToLowerInvariant();
        if (!allowedDomains.Any(domain => MatchesDomain(host, domain)))
        {
            var label = string.Join(" or ", allowedDomains);
            error = $"Please enter a valid {label} link.";
            return false;
        }

        error = null;
        return true;
    }

    private static bool ValidatePortfolio(string rawUrl, out string? error)
    {
        if (!TryParseHttpsUri(rawUrl, out var uri))
        {
            error = "Please enter a complete website link starting with https://.";
            return false;
        }

        var host = uri.Host.ToLowerInvariant();
        if (!host.Contains('.'))
        {
            error = "Please enter a valid website address.";
            return false;
        }

        if (ShortenerDomains.Contains(host) || ShortenerDomains.Any(d => host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase)))
        {
            error = "Please use your full website address instead of a shortened link.";
            return false;
        }

        if (SocialDomains.Any(domain => MatchesDomain(host, domain)))
        {
            error = "Please use the dedicated social link fields above for social profiles, and add your own website here.";
            return false;
        }

        error = null;
        return true;
    }

    private static bool TryParseHttpsUri(string rawUrl, out Uri uri)
    {
        var trimmed = rawUrl.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) &&
            string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(parsed.Host))
        {
            uri = parsed;
            return true;
        }

        uri = null!;
        return false;
    }

    private static bool MatchesDomain(string host, string domain) =>
        string.Equals(host, domain, StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
}
