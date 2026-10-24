namespace FS.Wheel.Core.Identity;

public static class CompanyEmail
{
    public static string Normalize(string email)
    {
        var normalized = EmailNormalizer.Normalize(email);
        if (!normalized.EndsWith("@FOUNDATIONSOFT.COM", StringComparison.Ordinal)
            || normalized.Count(character => character == '@') != 1)
        {
            throw new ArgumentException("Use an email address at @foundationsoft.com.", nameof(email));
        }
        return normalized;
    }
}
