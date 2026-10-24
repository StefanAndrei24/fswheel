using System.Globalization;
using System.Text;

namespace FS.Wheel.Core.Domain;

public static class SubmissionNameNormalizer
{
    public const int MinimumGraphemeCount = 2;
    public const int MaximumGraphemeCount = 40;

    public static SubmissionName Normalize(string? value, char requiredLetter)
    {
        if (requiredLetter is < 'A' or > 'Z')
        {
            throw new ArgumentOutOfRangeException(nameof(requiredLetter));
        }
        if (string.IsNullOrWhiteSpace(value))
        {
            throw InvalidName("A release name is required.");
        }

        var normalizedUnicode = value.Normalize(NormalizationForm.FormC);
        var displayBuilder = new StringBuilder(normalizedUnicode.Length);
        var previousWasWhitespace = false;
        foreach (var rune in normalizedUnicode.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                if (displayBuilder.Length > 0)
                {
                    previousWasWhitespace = true;
                }
                continue;
            }

            if (previousWasWhitespace)
            {
                displayBuilder.Append(' ');
                previousWasWhitespace = false;
            }
            if (!IsAllowed(rune))
            {
                throw InvalidName(
                    "Use only Unicode letters, digits, spaces, hyphens or apostrophes.");
            }
            displayBuilder.Append(rune.ToString());
        }

        var proposedName = displayBuilder.ToString();
        var graphemeCount = StringInfo.ParseCombiningCharacters(proposedName).Length;
        if (graphemeCount is < MinimumGraphemeCount or > MaximumGraphemeCount)
        {
            throw InvalidName(
                $"The release name must contain {MinimumGraphemeCount}-{MaximumGraphemeCount} characters.");
        }
        if (char.ToUpperInvariant(proposedName[0]) != requiredLetter)
        {
            throw new SubmissionNameValidationException(
                SubmissionNameValidationError.InvalidLetter,
                $"The release name must start with the letter {requiredLetter}.");
        }

        return new SubmissionName(
            proposedName,
            proposedName.ToUpperInvariant().Normalize(NormalizationForm.FormC));
    }

    private static bool IsAllowed(Rune rune)
    {
        var category = Rune.GetUnicodeCategory(rune);
        return category is UnicodeCategory.UppercaseLetter
            or UnicodeCategory.LowercaseLetter
            or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter
            or UnicodeCategory.OtherLetter
            or UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.EnclosingMark
            or UnicodeCategory.DecimalDigitNumber
            || rune.Value is '-' or '\'' or '’';
    }

    private static SubmissionNameValidationException InvalidName(string message)
    {
        return new SubmissionNameValidationException(
            SubmissionNameValidationError.InvalidName,
            message);
    }
}

public sealed record SubmissionName(string ProposedName, string NormalizedName);

public sealed class SubmissionNameValidationException : ArgumentException
{
    public SubmissionNameValidationException(
        SubmissionNameValidationError error,
        string message)
        : base(message)
    {
        Error = error;
    }

    public SubmissionNameValidationError Error { get; }
}

public enum SubmissionNameValidationError
{
    InvalidName,
    InvalidLetter,
}
