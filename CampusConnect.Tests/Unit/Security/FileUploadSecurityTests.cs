namespace CampusConnect.Tests.Unit.Security;

using CampusConnect.Application.Options;
using CampusConnect.Application.Rules;
using CampusConnect.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Xunit;

/// <summary>
/// Upload safety. This suite exists because "uploaded files cannot execute" is a stated
/// verification step for Phase 16, and the storage layer had no tests at all.
/// <para>
/// The threat is specific: an attacker controls the file name, the declared content type and the
/// bytes. The only trustworthy signal is the bytes themselves, so anything derived from the other
/// two is attacker input and must never reach a response header or a path on disk.
/// </para>
/// </summary>
public class FileUploadSecurityTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "cc-upload-tests",
        Guid.NewGuid().ToString("N"));

    private readonly StorageOptions _options = new() { MaxFileSizeInMb = 1 };

    private LocalFileStorage Storage()
    {
        // RootPath cannot be assigned in the field initialiser because _root is initialised
        // first but is not a compile-time constant.
        _options.RootPath = _root;
        return new LocalFileStorage(Options.Create(_options));
    }

    private static Stream Bytes(string content)
    {
        var stream = new MemoryStream();
        var writer = new StreamWriter(stream);
        writer.Write(content);
        writer.Flush();
        stream.Position = 0;
        return stream;
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }

        GC.SuppressFinalize(this);
    }
    [Theory]
    [InlineData("payload.aspx")]
    [InlineData("payload.ashx")]
    [InlineData("payload.php")]
    [InlineData("payload.jsp")]
    [InlineData("payload.html")]
    [InlineData("payload.svg")]
    [InlineData("payload.js")]
    [InlineData("payload.exe")]
    [InlineData("payload.dll")]
    [InlineData("payload.bat")]
    [InlineData("payload.ps1")]
    [InlineData("payload.sh")]
    [InlineData("payload.jar")]
    [InlineData("payload.com")]
    [InlineData("payload.cert")]
    public async Task AnExecutableOrScriptExtension_ShouldBeRejected(string fileName)
    {
        var storage = Storage();

        // The decisive check. None of these may ever reach disk, whatever the bytes claim.
        var act = async () => await storage.SaveAsync(Bytes("MZ..."), fileName, "materials");

        await act.Should().ThrowAsync<InvalidFileExtensionException>();
    }

    [Fact]
    public void ADisguisedExecutable_ShouldBeRejectedByItsSignature()
    {
        // A Windows PE executable renamed to .pdf. The extension check passes; only the magic
        // number catches it. This is exactly what the allow-list alone cannot stop.
        byte[] pe = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];

        var decision = MaterialUploadPolicy.Evaluate(
            new MaterialUploadFacts("innocent.pdf", "application/pdf", pe.Length, pe),
            _options.AllowedExtensions,
            _options.MaxFileSizeInBytes);

        decision.IsValid.Should().BeFalse();
        decision.Violations.Should().Contain(v => v.Code == MaterialRuleCodes.SignatureMismatch);
    }

    [Fact]
    public async Task AnAllowedExtension_ShouldProduceARandomisedStoredName()
    {
        var storage = Storage();

        var stored = await storage.SaveAsync(Bytes("%PDF-1.4 test"), "Lecture 1.pdf", "materials");

        // The client-supplied name must never touch disk. A guessable name turns a
        // download-only endpoint into a directly reachable one.
        stored.StoredFileName.Should().NotContain("Lecture");
        stored.StoredFileName.Should().MatchRegex("^[0-9a-f]{32}\\.pdf$");

        // The original name survives only as metadata for the Content-Disposition header.
        stored.OriginalFileName.Should().Be("Lecture 1.pdf");
    }

    [Fact]
    public async Task APathTraversalInTheFileName_ShouldNotEscapeTheRoot()
    {
        var storage = Storage();

        // GetExtension on "../../evil.txt" is ".txt", which passes the allow-list. Traversal must
        // still be impossible because only the extension is ever used on disk.
        var stored = await storage.SaveAsync(
            Bytes("hello"), "../../../etc/evil.txt", "materials");

        Path.GetFullPath(Path.Combine(_root, stored.RelativePath))
            .Should().StartWith(Path.GetFullPath(_root));
    }
    [Fact]
    public async Task ReadingOutsideTheRoot_ShouldReturnNull()
    {
        var storage = Storage();

        // Traversal in the *stored* name is the read-side attack. It must resolve to null rather
        // than reading an arbitrary file.
        string[] attempts =
        [
            "../../../etc/passwd",
            "..\\..\\windows\\system32\\config\\sam",
            "/etc/passwd",
            "C:\\Windows\\win.ini"
        ];

        foreach (var attempt in attempts)
        {
            var stream = await storage.OpenReadAsync(attempt, "materials");

            stream.Should().BeNull($"'{attempt}' must not resolve to a readable file");
        }
    }

    [Fact]
    public async Task ReadingWithAnEmptyStoredName_ShouldReturnNull()
    {
        var storage = Storage();

        (await storage.OpenReadAsync("", "materials")).Should().BeNull();
        (await storage.OpenReadAsync("   ", "materials")).Should().BeNull();
    }

    [Fact]
    public async Task ASavedFile_ShouldBeReadableByItsStoredName()
    {
        // The date-partitioned lookup has to actually work, or the hardening above would be
        // worthless: every download would 404.
        var storage = Storage();

        var stored = await storage.SaveAsync(Bytes("%PDF-1.4 body"), "notes.pdf", "materials");

        var stream = await storage.OpenReadAsync(stored.StoredFileName, "materials");

        stream.Should().NotBeNull();

        using var reader = new StreamReader(stream!);
        (await reader.ReadToEndAsync()).Should().Contain("%PDF-1.4");
    }

    [Fact]
    public async Task DeletingAMissingFile_ShouldReportFalseRatherThanThrow()
    {
        var storage = Storage();

        var deleted = await storage.DeleteAsync("does-not-exist.pdf", "materials");

        deleted.Should().BeFalse();
    }
}
