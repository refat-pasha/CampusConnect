namespace CampusConnect.Tests.Unit.Security;

using CampusConnect.Application.Rules;
using FluentAssertions;
using Xunit;

/// <summary>
/// Guards the fix for a stored-XSS vector: a submission's <c>ContentType</c> column holds the
/// value the uploading browser declared, and echoing it into a response header let a student
/// upload something claiming <c>text/html</c> and have the download action render it as a page in
/// the application's own origin — with the victim's session.
/// <para>
/// The rule is simple and worth stating: nothing derived from client input may reach a
/// <c>Content-Type</c> response header.
/// </para>
/// </summary>
public class StoredFileContentTypeTests
{
    [Theory]
    [InlineData(".pdf", "application/pdf")]
    [InlineData(".png", "image/png")]
    [InlineData(".jpg", "image/jpeg")]
    [InlineData(".jpeg", "image/jpeg")]
    [InlineData(".gif", "image/gif")]
    [InlineData(".txt", "text/plain")]
    public void AnInactiveType_ShouldBeServedWithItsOwnType(string extension, string expected)
    {
        // These cannot execute script in the app's origin, so rendering them is safe and better
        // for the user than forcing a download.
        StoredFileContentType.ForDownload(extension).Should().Be(expected);
    }

    [Theory]
    [InlineData(".doc")]
    [InlineData(".docx")]
    [InlineData(".xls")]
    [InlineData(".xlsx")]
    [InlineData(".ppt")]
    [InlineData(".pptx")]
    [InlineData(".zip")]
    public void AnActiveType_ShouldBeForcedToADownload(string extension)
    {
        // Office and archive formats are not rendered inline: a browser rendering one of these
        // from the app's origin is a needless attack surface for no benefit, since the user only
        // wants the file.
        StoredFileContentType.ForDownload(extension)
            .Should().Be(StoredFileContentType.AlwaysDownload);
    }

    [Theory]
    [InlineData(".html")]
    [InlineData(".htm")]
    [InlineData(".svg")]
    [InlineData(".js")]
    [InlineData(".xhtml")]
    public void AScriptOrMarkupType_ShouldNeverBeServedInline(string extension)
    {
        // The decisive assertion. ContentTypeFor maps unknown extensions to octet-stream, and
        // even if one of these ever gained a mapping, the allow-list check would refuse it.
        StoredFileContentType.ForDownload(extension)
            .Should().Be(StoredFileContentType.AlwaysDownload);
    }

    [Fact]
    public void AnUnknownExtension_ShouldBeForcedToADownload()
    {
        StoredFileContentType.ForDownload(".exe")
            .Should().Be(StoredFileContentType.AlwaysDownload);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AMissingExtension_ShouldBeForcedToADownload(string? extension)
    {
        // No extension means no way to know what the bytes are, so it must not be rendered.
        StoredFileContentType.ForDownload(extension)
            .Should().Be(StoredFileContentType.AlwaysDownload);
    }

    [Fact]
    public void AnUppercaseExtension_ShouldStillResolve()
    {
        // Windows and browsers routinely send ".PDF"; a case-sensitive lookup would silently
        // downgrade every real upload to a download.
        StoredFileContentType.ForDownload(".PDF").Should().Be("application/pdf");
    }

    [Fact]
    public void AlwaysDownload_ShouldBeOctetStream()
    {
        // Named in one place so a caller cannot accidentally pass "text/html" as the fallback.
        StoredFileContentType.AlwaysDownload.Should().Be("application/octet-stream");
    }
}
