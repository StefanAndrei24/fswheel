using System.Globalization;
using System.Text;

namespace FS.Wheel.Core.Domain;

public static class ProductSpaceNaming
{
    public const int MinimumNameLength = 3;
    public const int MaximumNameLength = 120;
    private const int MaximumSlugBaseLength = 72;

    public static string NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("The product space name is required.", nameof(value));
        }

        var result = new StringBuilder(value.Length);
        var pendingSpace = false;
        foreach (var character in value.Trim())
        {
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = result.Length > 0;
                continue;
            }

            if (char.IsControl(character))
            {
                throw new ArgumentException(
                    "The product space name cannot contain control characters.",
                    nameof(value));
            }

            if (pendingSpace)
            {
                result.Append(' ');
                pendingSpace = false;
            }

            result.Append(character);
        }

        if (result.Length < MinimumNameLength || result.Length > MaximumNameLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                $"The product space name must contain between {MinimumNameLength} and {MaximumNameLength} characters.");
        }

        return result.ToString().Normalize(NormalizationForm.FormC);
    }

    public static string CreateSlugBase(string normalizedName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedName);

        var decomposedName = normalizedName.Normalize(NormalizationForm.FormD);
        var slug = new StringBuilder(Math.Min(decomposedName.Length, MaximumSlugBaseLength));
        var pendingSeparator = false;
        foreach (var character in decomposedName)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var lowered = char.ToLowerInvariant(character);
            if (lowered is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                if (pendingSeparator && slug.Length > 0 && slug.Length < MaximumSlugBaseLength)
                {
                    slug.Append('-');
                }

                pendingSeparator = false;
                if (slug.Length < MaximumSlugBaseLength)
                {
                    slug.Append(lowered);
                }
            }
            else
            {
                pendingSeparator = slug.Length > 0;
            }
        }

        return slug.Length == 0 ? "project" : slug.ToString().TrimEnd('-');
    }
}
