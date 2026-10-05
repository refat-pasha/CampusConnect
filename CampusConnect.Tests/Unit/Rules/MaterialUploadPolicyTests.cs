namespace CampusConnect.Tests.Unit.Rules;

using CampusConnect.Application.Rules;
using FluentAssertions;

/// <summary>
/// Upload validation. The signature cases matter most: an extension and a browser-supplied
/// content type are both attacker-controlled, so "evil.exe renamed to notes.pdf" passes every
/// check except the one that actually looks at the bytes.
/// </summary>
public class MaterialUploadPolicyTests
{
    private static readonly string[] Allowed = [".pdf", ".png", ".jpg", ".zip", ".txt", ".docx"];
    private const long MaxSize = 20L * 1024 * 1024;

    private static byte[] Pdf => [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A, 0x25];
    private static byte[] Exe => [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00];
    private static byte[] Png => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];

    private static UploadValidation Evaluate(
        string name, byte[] header, long size = 1024, string declared = "application/pdf")
        => MaterialUploadPolicy.Evaluate(
            new MaterialUploadFacts(name, declared, size, header), Allowed, MaxSize);

    [Fact]
    public void Evaluate_WithARealPdf_ShouldBeAccepted()
    {
        Evaluate("notes.pdf", Pdf).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenAnExecutableIsRenamedToPdf_ShouldBeRejected()
    {
        // The whole point of the signature check. Both the extension and the declared content
        // type here are exactly what a real attacker would send: a valid .pdf name and
        // application/pdf.
        var result = Evaluate("notes.pdf", Exe);

        result.IsValid.Should().BeFalse();
        result.Violations.Should()
            .ContainSingle(v => v.Code == MaterialRuleCodes.SignatureMismatch);
    }

    [Fact]
    public void Evaluate_WhenAPngIsRenamedToPdf_ShouldBeRejected()
    {
        Evaluate("image.pdf", Png).Violations
            .Should().ContainSingle(v => v.Code == MaterialRuleCodes.SignatureMismatch);
    }

    [Fact]
    public void Evaluate_WithADisallowedExtension_ShouldBeRejected()
    {
        // An .exe is refused on the extension alone, before the signature check matters.
        var result = Evaluate("payload.exe", Exe);

        result.IsValid.Should().BeFalse();
        result.Violations.Should()
            .Contain(v => v.Code == MaterialRuleCodes.ExtensionNotAllowed);
    }

    [Fact]
    public void Evaluate_WhenOversized_ShouldBeRejectedWithBothSizes()
    {
        var result = Evaluate("big.pdf", Pdf, MaxSize + 1);

        result.IsValid.Should().BeFalse();

        var violation = result.Violations
            .Single(v => v.Code == MaterialRuleCodes.FileTooLarge);

        // The message must be actionable: a bare "too large" tells the teacher nothing about
        // whether it was 21 MB or 400 MB.
        violation.Message.Should().Contain("exceeds");
        violation.Message.Should().Contain("20 MB");
    }

    [Fact]
    public void Evaluate_WhenExactlyAtTheLimit_ShouldBeAccepted()
    {
        Evaluate("exact.pdf", Pdf, MaxSize).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenEmpty_ShouldBeRejected()
    {
        Evaluate("empty.pdf", Pdf, 0).Violations
            .Should().ContainSingle(v => v.Code == MaterialRuleCodes.FileEmpty);
    }

    [Fact]
    public void Evaluate_WithNoExtension_ShouldBeRejected()
    {
        var result = Evaluate("README", Pdf);

        result.IsValid.Should().BeFalse();
        result.Violations.Should()
            .ContainSingle(v => v.Code == MaterialRuleCodes.ExtensionNotAllowed);
    }

    [Fact]
    public void Evaluate_WhenExtensionIsUppercase_ShouldStillBeAccepted()
    {
        // Extensions arrive from Windows users as ".PDF" regularly; rejecting those would be a
        // needless failure with no security benefit.
        Evaluate("NOTES.PDF", Pdf).IsValid.Should().BeTrue();
    }

    [Fact]
    public void ContentTypeFor_ShouldResolveFromTheExtensionNotTheBrowser()
    {
        // The client's content type is attacker-controlled; the extension is at least
        // constrained to the allow-list.
        MaterialUploadPolicy.ContentTypeFor(".pdf").Should().Be("application/pdf");
        MaterialUploadPolicy.ContentTypeFor(".exe").Should().Be("application/octet-stream");
    }

    [Fact]
    public void SignatureMatches_ForATextFile_ShouldTrustTheExtension()
    {
        // .txt has no magic number, so pretending to check it would be worse than saying so.
        MaterialUploadPolicy.SignatureMatches(".txt", [0x68, 0x65, 0x6C, 0x6C, 0x6F]).Should().BeTrue();
    }

    [Fact]
    public void SignatureMatches_WithATruncatedHeader_ShouldNotMatch()
    {
        // Two bytes of a PNG is not a PNG; treating it as a match would let a truncated or
        // crafted header through.
        MaterialUploadPolicy.SignatureMatches(".png", [0x89, 0x50]).Should().BeFalse();
    }

    [Fact]
    public void SignatureMatches_ForZip_ShouldAcceptTheEmptyArchiveHeader()
    {
        // An empty zip starts PK\x05\x06, not PK\x03\x04. Missing it would reject a valid file.
        MaterialUploadPolicy.SignatureMatches(".zip", [0x50, 0x4B, 0x05, 0x06]).Should().BeTrue();
    }
}
