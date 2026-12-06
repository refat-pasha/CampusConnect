namespace CampusConnect.Tests.Unit.Common;

using System.Globalization;
using CampusConnect.Application.Common;
using FluentAssertions;
using Xunit;

/// <summary>
/// Money must render identically on every host.
/// <para>
/// This exists because a CI run on Linux failed with <c>Expected "…" to start with "$7,000", but
/// "¤7,000" differs near "¤,"</c>. <c>ToString("C0")</c> formats with the ambient culture, and
/// the Linux default is invariant — so the dashboard tile a student reads as "$7,000" on a
/// developer's machine read "¤7,000" in the build that ships it. The tests below swap the
/// current culture deliberately, which is the only way this reproduces on a Windows box where
/// the ambient culture already happens to be en-US.
/// </para>
/// </summary>
public class MoneyFormatTests
{
    private static string FormatUnder(string culture, decimal value)
    {
        var previous = CultureInfo.CurrentCulture;
        var previousUi = CultureInfo.CurrentUICulture;

        try
        {
            var target = CultureInfo.GetCultureInfo(culture);
            CultureInfo.CurrentCulture = target;
            CultureInfo.CurrentUICulture = target;

            return MoneyFormat.Display(value);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("")]              // invariant, which is what a Linux CI runner reports
    [InlineData("fr-FR")]         // comma decimal separator
    [InlineData("de-DE")]         // dot grouping, comma decimal
    [InlineData("bn-BD")]         // the institution's own locale
    public void Display_ShouldIgnoreTheAmbientCulture(string culture)
    {
        FormatUnder(culture, 7000m).Should().Be(
            "$7,000",
            "a figure a student is asked to pay must not change shape with the host's locale");
    }

    [Fact]
    public void Display_ShouldGroupThousands()
        => MoneyFormat.Display(52700m).Should().Be("$52,700");

    [Fact]
    public void Display_ShouldRoundToWholeCurrency()
        => MoneyFormat.Display(1234.56m).Should().Be("$1,235");

    [Fact]
    public void Display_ShouldHandleZero()
        => MoneyFormat.Display(0m).Should().Be("$0");
}
