using FS.Wheel.Core.Identity;
using Xunit;

namespace FS.Wheel.UnitTests;

public sealed class CompanyEmailTests
{
    [Fact]
    public void NormalizesCaseAndWhitespace() => Assert.Equal("NAME@FOUNDATIONSOFT.COM", CompanyEmail.Normalize(" Name@FoundationSoft.com "));

    [Theory]
    [InlineData("name@sub.foundationsoft.com")]
    [InlineData("name@evilfoundationsoft.com")]
    [InlineData("name@foundationsoft.com.evil.com")]
    [InlineData("name@gmail.com")]
    [InlineData("invalid")]
    public void RejectsOtherDomains(string email) => Assert.Throws<ArgumentException>(() => CompanyEmail.Normalize(email));
}
