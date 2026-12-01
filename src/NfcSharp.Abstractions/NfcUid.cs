namespace NfcSharp;

/// <summary>
/// The unique identifier (UID / serial number) of a contactless tag.
/// </summary>
/// <remarks>
/// ISO/IEC 14443-A tags use 4, 7 or 10 byte UIDs, ISO/IEC 15693 tags use 8 byte UIDs
/// and FeliCa uses 8 byte identifiers. This type is a small immutable value object so
/// it can be used safely across async boundaries.
/// </remarks>
public readonly struct NfcUid : IEquatable<NfcUid>
{
    private readonly byte[]? _bytes;

    public NfcUid(ReadOnlySpan<byte> bytes)
    {
        _bytes = bytes.IsEmpty ? null : bytes.ToArray();
    }

    public static NfcUid Empty => default;

    public int Length => _bytes?.Length ?? 0;

    public bool IsEmpty => _bytes is null;

    public ReadOnlySpan<byte> Span => _bytes ?? [];

    public bool Equals(NfcUid other) => Span.SequenceEqual(other.Span);

    public override bool Equals(object? obj) => obj is NfcUid other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var b in Span)
        {
            hash.Add(b);
        }

        return hash.ToHashCode();
    }

    /// <summary>Returns the UID as uppercase hexadecimal (for example <c>04A1B2C3D4E580</c>).</summary>
    public override string ToString() => Hex.Encode(Span);

    public static bool operator ==(NfcUid left, NfcUid right) => left.Equals(right);

    public static bool operator !=(NfcUid left, NfcUid right) => !left.Equals(right);
}
