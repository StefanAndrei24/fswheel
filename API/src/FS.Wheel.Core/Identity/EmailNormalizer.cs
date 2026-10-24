using System.Net.Mail;
using System.Text;

namespace FS.Wheel.Core.Identity;

public static class EmailNormalizer
{
    public static string Normalize(string email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        var trimmed = email.Trim().Normalize(NormalizationForm.FormC);
        if (trimmed.Length > 320
            || !MailAddress.TryCreate(trimmed, out var address)
            || !address.Address.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("A valid email address is required.", nameof(email));
        }

        return trimmed.ToUpperInvariant();
    }
}
