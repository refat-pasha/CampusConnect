namespace CampusConnect.Domain.Common;

/// <summary>
/// Generates time-ordered GUIDs (v7 layout). Sequential keys keep clustered-index
/// inserts append-only, which avoids the page-splitting that random GUIDs cause.
/// </summary>
public static class NewId
{
    public static Guid Next() => Create(Guid.NewGuid());

    private static Guid Create(Guid source)
    {
        Span<byte> bytes = stackalloc byte[16];
        source.TryWriteBytes(bytes);

        // Stamp the 48-bit big-endian Unix millisecond timestamp into bytes 0..5.
        // Written explicitly so the byte order does not depend on Guid memory layout.
        var unixMs = (ulong)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        bytes[0] = (byte)(unixMs >> 40);
        bytes[1] = (byte)(unixMs >> 32);
        bytes[2] = (byte)(unixMs >> 24);
        bytes[3] = (byte)(unixMs >> 16);
        bytes[4] = (byte)(unixMs >> 8);
        bytes[5] = (byte)unixMs;

        // RFC 4122 version 7 + variant bits.
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x70);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);

        return new Guid(bytes);
    }
}