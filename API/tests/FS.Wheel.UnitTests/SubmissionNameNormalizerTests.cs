using FS.Wheel.Core.Domain;
using Xunit;

namespace FS.Wheel.UnitTests;

public sealed class SubmissionNameNormalizerTests
{
    [Fact]
    public void NormalizesUnicodeAndCollapsesWhitespace()
    {
        var result = SubmissionNameNormalizer.Normalize(
            "  Aurora\t  Re\u0301lease  ",
            'A');

        Assert.Equal("Aurora Rélease", result.ProposedName);
        Assert.Equal("AURORA RÉLEASE", result.NormalizedName);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("A release!")]
    [InlineData("A_release")]
    public void RejectsInvalidLengthOrCharacters(string value)
    {
        var exception = Assert.Throws<SubmissionNameValidationException>(
            () => SubmissionNameNormalizer.Normalize(value, 'A'));

        Assert.Equal(SubmissionNameValidationError.InvalidName, exception.Error);
    }

    [Fact]
    public void RejectsANameThatDoesNotStartWithTheRequiredLetter()
    {
        var exception = Assert.Throws<SubmissionNameValidationException>(
            () => SubmissionNameNormalizer.Normalize("Borealis", 'A'));

        Assert.Equal(SubmissionNameValidationError.InvalidLetter, exception.Error);
    }

    [Fact]
    public void AllowsUnicodeLettersDigitsHyphensAndApostrophes()
    {
        var result = SubmissionNameNormalizer.Normalize("A Élan-7 d’Azur", 'A');

        Assert.Equal("A Élan-7 d’Azur", result.ProposedName);
    }
}
