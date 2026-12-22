using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Numaish.Interfaces;
using Numaish.Options;

namespace Numaish.Services;

public sealed partial class SpamFilter : ISpamFilter
{
    private const int MinLettersForUppercaseCheck = 10;
    private const double MaxUppercaseRatio = 0.30;

    private readonly IOptionsMonitor<NumaishOptions> _options;

    public SpamFilter(IOptionsMonitor<NumaishOptions> options)
    {
        _options = options;
    }

    public bool ContainsSpam(string? text, bool allowPhoneNumbers = false)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var normalized = text.Trim();

        if (UrlRegex().IsMatch(normalized) || EmailRegex().IsMatch(normalized))
        {
            return true;
        }

        if (!allowPhoneNumbers && ContainsPhoneNumber(normalized))
        {
            return true;
        }

        if (RepeatedCharRegex().IsMatch(normalized))
        {
            return true;
        }

        if (ExceedsUppercaseRatio(normalized))
        {
            return true;
        }

        var bannedWords = _options.CurrentValue.BannedWords;
        if (bannedWords is { Count: > 0 })
        {
            foreach (var word in bannedWords)
            {
                if (string.IsNullOrWhiteSpace(word))
                {
                    continue;
                }

                var pattern = $@"\b{Regex.Escape(word.Trim())}\b";
                if (Regex.IsMatch(normalized, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool ContainsPhoneNumber(string text)
    {
        foreach (Match match in PhoneCandidateRegex().Matches(text))
        {
            var digitCount = match.Value.Count(char.IsDigit);
            if (digitCount >= 7)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ExceedsUppercaseRatio(string text)
    {
        var totalLetters = 0;
        var uppercaseLetters = 0;

        foreach (var ch in text)
        {
            if (char.IsLetter(ch))
            {
                totalLetters++;
                if (char.IsUpper(ch))
                {
                    uppercaseLetters++;
                }
            }
        }

        if (totalLetters < MinLettersForUppercaseCheck)
        {
            return false;
        }

        return (double)uppercaseLetters / totalLetters > MaxUppercaseRatio;
    }

    [GeneratedRegex(
        @"(?i)(https?://\S+|www\.\S+|\b[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.(?:com|net|org|pk|co|io|info|biz|me|ly|app|dev|xyz|shop|store|art|online|site|link|live|club|tv|uk|us|in|de|fr)\b(?:/\S*)?)",
        RegexOptions.CultureInvariant)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(
        @"(?i)\b[a-z0-9._%+\-]+@[a-z0-9.\-]+\.[a-z]{2,}\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(
        @"\+?\d[\d\s\-().]{5,}\d",
        RegexOptions.CultureInvariant)]
    private static partial Regex PhoneCandidateRegex();

    [GeneratedRegex(
        @"(.)\1{5,}",
        RegexOptions.CultureInvariant)]
    private static partial Regex RepeatedCharRegex();
}
