using System.Diagnostics.CodeAnalysis;
using NfcSharp.Protocols;

namespace NfcSharp.Testing;

/// <summary>
/// A programmable in-memory tag. The handler receives the request frame and returns
/// the response frame, so tests can emulate any protocol without hardware.
/// </summary>
public sealed class FakeNfcTag : INfcTag, INfcTransceiver
{
    private readonly Func<byte[], byte[]> _handler;

    public FakeNfcTag(
        NfcUid uid,
        NfcTechnology technologies,
        Func<byte[], byte[]> handler,
        NfcCrcHandling crcHandling = NfcCrcHandling.Transparent,
        string? platformTagType = "Fake")
    {
        ArgumentNullException.ThrowIfNull(handler);
        Uid = uid;
        Technologies = technologies;
        _handler = handler;
        CrcHandling = crcHandling;
        PlatformTagType = platformTagType;
    }

    public NfcUid Uid { get; }

    public NfcTechnology Technologies { get; }

    public string? PlatformTagType { get; }

    public NfcCrcHandling CrcHandling { get; }

    public bool IsLost { get; set; }

    /// <summary>Last frame received, useful for assertions.</summary>
    public byte[]? LastRequest { get; private set; }

    public bool TryGetCapability<T>([NotNullWhen(true)] out T? capability)
        where T : class
    {
        if (this is T self)
        {
            capability = self;
            return true;
        }

        capability = null;
        return false;
    }

    public object? GetCapability(Type capabilityType)
    {
        ArgumentNullException.ThrowIfNull(capabilityType);
        return capabilityType.IsInstanceOfType(this) ? this : null;
    }

    public Task<byte[]> TransceiveAsync(
        ReadOnlyMemory<byte> frame,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (IsLost)
        {
            throw new NfcTagLostException("The fake tag was removed from the field.");
        }

        LastRequest = frame.ToArray();
        return Task.FromResult(_handler(LastRequest));
    }
}

/// <summary>Convenience helpers for assertions on fake frames.</summary>
public static class FakeFrame
{
    /// <summary>Wraps a payload in a CRC frame when the fake expects caller supplied CRCs.</summary>
    public static byte[] WithCrc(NfcCrcHandling handling, ReadOnlySpan<byte> payload)
        => handling == NfcCrcHandling.None ? Crc16.WithCrc(payload) : payload.ToArray();
}
