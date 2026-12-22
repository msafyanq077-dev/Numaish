namespace Numaish.Interfaces;

public interface ISpamFilter
{
    bool ContainsSpam(string? text, bool allowPhoneNumbers = false);
}
