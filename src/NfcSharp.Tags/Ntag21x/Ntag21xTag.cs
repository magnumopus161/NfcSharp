using NfcSharp.Ndef;
using NfcSharp.Protocols;

namespace NfcSharp.Tags.Ntag21x;

/// <summary>
/// High level driver for the NXP NTAG21x family (NTAG213 / NTAG215 / NTAG216).
/// </summary>
/// <remarks>
/// <para>
/// Works over any <see cref="INfcTransceiver"/>. CRC handling is delegated to
/// <see cref="INfcTransceiver.CrcHandling"/>, so the same driver runs on Android
/// (<c>NfcA</c> appends the CRC) and iOS (<c>SendMiFareCommand</c> appends the CRC)
/// as well as on transports that expect a caller supplied CRC.
/// </para>
/// <para>
/// The NTAG21x command set is a MIFARE Ultralight superset: page addresses are
/// 4 bytes wide, page 0..2 are manufacturer data, page 3 is the NDEF capability
/// container and page 4 onwards is user memory.
/// </para>
/// </remarks>
public sealed class Ntag21xTag
{
    private readonly INfcTransceiver _transceiver;

    public Ntag21xTag(NfcUid uid, Ntag21xProfile profile, INfcTransceiver transceiver)
    {
        ArgumentNullException.ThrowIfNull(transceiver);

        if (profile.Variant == Ntag21xVariant.Unknown)
        {
            throw new ArgumentException("A known NTAG21x profile is required.", nameof(profile));
        }

        Uid = uid;
        Profile = profile;
        _transceiver = transceiver;
    }

    public NfcUid Uid { get; }

    public Ntag21xProfile Profile { get; }

    public Ntag21xVariant Variant => Profile.Variant;

    public INfcTransceiver Transceiver => _transceiver;

    /// <summary>True when the tag looks like a MIFARE Ultralight/NTAG over NFC-A.</summary>
    public static bool IsCandidate(INfcTag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        return tag.GetTransceiver() is not null
            && (tag.Technologies & (NfcTechnology.NfcA | NfcTechnology.MifareUltralight)) != 0;
    }

    /// <summary>Detects the variant through <c>GET_VERSION</c> and creates a driver.</summary>
    /// <exception cref="NfcUnsupportedException">The tag is not a supported NTAG21x.</exception>
    public static async Task<Ntag21xTag> ConnectAsync(INfcTag tag, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tag);
        var transceiver = tag.RequireTransceiver();

        var version = await ReadVersionCoreAsync(transceiver, cancellationToken).ConfigureAwait(false);
        if (!version.IsNxp || version.Variant == Ntag21xVariant.Unknown)
        {
            throw new NfcUnsupportedException(
                $"Tag {tag.Uid} is not a supported NTAG21x ({version}).");
        }

        return new Ntag21xTag(tag.Uid, Ntag21xProfile.For(version.Variant), transceiver);
    }

    /// <summary>Detects the variant, returning <see langword="null"/> when unsupported.</summary>
    public static async Task<Ntag21xTag?> TryConnectAsync(INfcTag tag, CancellationToken cancellationToken = default)
    {
        try
        {
            return await ConnectAsync(tag, cancellationToken).ConfigureAwait(false);
        }
        catch (NfcException)
        {
            return null;
        }
    }

    /// <summary>Creates a driver for a known variant without probing the tag.</summary>
    public static Ntag21xTag Open(INfcTag tag, Ntag21xVariant variant)
    {
        ArgumentNullException.ThrowIfNull(tag);
        return new Ntag21xTag(tag.Uid, Ntag21xProfile.For(variant), tag.RequireTransceiver());
    }

    /// <summary>Sends <c>GET_VERSION</c> and parses the response.</summary>
    public async Task<Ntag21xVersion> ReadVersionAsync(CancellationToken cancellationToken = default)
    {
        var response = await ExchangeAsync(
                new byte[] { Ntag21xCommands.GetVersion }, expectCrc: true, cancellationToken)
            .ConfigureAwait(false);
        return Ntag21xVersion.Parse(response.Span);
    }

    /// <summary>Reads <paramref name="pageCount"/> consecutive pages (4 bytes each).</summary>
    public Task<byte[]> ReadPagesAsync(int startPage, int pageCount, CancellationToken cancellationToken = default)
    {
        if (startPage < 0 || startPage > Profile.TotalPages || startPage > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(startPage));
        }

        if (pageCount < 0
            || pageCount > Profile.TotalPages - startPage
            || (pageCount > 0 && startPage + pageCount - 1 > byte.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(pageCount));
        }

        return ReadPagesCoreAsync(startPage, pageCount, cancellationToken);
    }

    /// <summary>Writes exactly one page of four bytes.</summary>
    public async Task WritePageAsync(
        int page,
        ReadOnlyMemory<byte> pageData,
        CancellationToken cancellationToken = default)
    {
        if (page < 0 || page >= Profile.TotalPages || page > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(page));
        }

        if (page < Ntag21xProfile.CapabilityContainerPage)
        {
            throw new NfcProtocolException("Pages 0..2 hold manufacturer data and must not be written.");
        }

        if (pageData.Length != 4)
        {
            throw new ArgumentException("NTAG21x pages are exactly four bytes.", nameof(pageData));
        }

        var command = new byte[6];
        command[0] = Ntag21xCommands.Write;
        command[1] = (byte)page;
        pageData.Span.CopyTo(command.AsSpan(2));

        var response = await ExchangeAsync(command, expectCrc: false, cancellationToken).ConfigureAwait(false);
        var acknowledged = (_transceiver.CrcHandling == NfcCrcHandling.Transparent && response.Length == 0)
            || (response.Length >= 1 && response.Span[0] == Ntag21xCommands.Ack);
        if (!acknowledged)
        {
            throw new NfcUnexpectedResponseException(
                $"NTAG write of page {page} was not acknowledged.", response);
        }
    }

    /// <summary>Reads arbitrary bytes, using page aligned reads internally.</summary>
    public async Task<byte[]> ReadAbsoluteAsync(
        int byteOffset,
        int count,
        CancellationToken cancellationToken = default)
    {
        var totalBytes = Profile.TotalPages * 4;
        if (byteOffset < 0 || byteOffset > totalBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(byteOffset));
        }

        if (count < 0 || count > totalBytes - byteOffset)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        if (count == 0)
        {
            return [];
        }

        var firstPage = byteOffset / 4;
        var lastPage = (byteOffset + count - 1) / 4;
        var pages = await ReadPagesCoreAsync(firstPage, lastPage - firstPage + 1, cancellationToken)
            .ConfigureAwait(false);

        var start = byteOffset - (firstPage * 4);
        return pages.AsSpan(start, count).ToArray();
    }

    /// <summary>Writes arbitrary bytes with read-modify-write for partial pages.</summary>
    public async Task WriteAbsoluteAsync(
        int byteOffset,
        ReadOnlyMemory<byte> data,
        CancellationToken cancellationToken = default)
    {
        var totalBytes = Profile.TotalPages * 4;
        if (byteOffset < 0 || byteOffset > totalBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(byteOffset));
        }

        if (data.Length > totalBytes - byteOffset)
        {
            throw new ArgumentOutOfRangeException(nameof(data));
        }

        if (data.IsEmpty)
        {
            return;
        }

        var firstWritablePage = Ntag21xProfile.CapabilityContainerPage;
        if (byteOffset < firstWritablePage * 4)
        {
            throw new NfcProtocolException(
                "Pages 0..2 hold manufacturer data and must not be written.");
        }

        var end = byteOffset + data.Length;
        var firstPage = byteOffset / 4;
        var lastPage = (end - 1) / 4;
        var pageCount = lastPage - firstPage + 1;

        var buffer = await ReadPagesCoreAsync(firstPage, pageCount, cancellationToken).ConfigureAwait(false);
        var start = byteOffset - (firstPage * 4);
        data.Span.CopyTo(buffer.AsSpan(start));

        for (var i = 0; i < pageCount; i++)
        {
            await WritePageAsync(firstPage + i, buffer.AsMemory(i * 4, 4), cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <summary>Reads user memory, <paramref name="offset"/> counted from the first user byte.</summary>
    public Task<byte[]> ReadUserMemoryAsync(
        int offset,
        int count,
        CancellationToken cancellationToken = default)
    {
        GuardUserRange(offset, count);
        return ReadAbsoluteAsync(Ntag21xProfile.UserMemoryByteOffset + offset, count, cancellationToken);
    }

    /// <summary>Writes user memory, <paramref name="offset"/> counted from the first user byte.</summary>
    public Task WriteUserMemoryAsync(
        int offset,
        ReadOnlyMemory<byte> data,
        CancellationToken cancellationToken = default)
    {
        GuardUserRange(offset, data.Length);
        return WriteAbsoluteAsync(Ntag21xProfile.UserMemoryByteOffset + offset, data, cancellationToken);
    }

    /// <summary>Reads a 24 bit counter through <c>READ_CNT</c>.</summary>
    public async Task<uint> ReadCounterAsync(byte counterAddress, CancellationToken cancellationToken = default)
    {
        var command = new byte[] { Ntag21xCommands.ReadCounter, counterAddress };
        var response = await ExchangeAsync(command, expectCrc: true, cancellationToken).ConfigureAwait(false);
        return Ntag21xCounter.Parse(response.Span);
    }

    /// <summary>
    /// Reads the 32 byte ECC originality signature through <c>READ_SIG</c>.
    /// </summary>
    /// <remarks>
    /// Verification is left to the caller: the signature is ECDSA over secp128r1 with
    /// NXP's published NTAG public key, and requires a validated UID and message.
    /// </remarks>
    public async Task<byte[]> ReadSignatureAsync(CancellationToken cancellationToken = default)
    {
        var command = new byte[] { Ntag21xCommands.ReadSignature, 0x00 };
        var response = await ExchangeAsync(command, expectCrc: true, cancellationToken).ConfigureAwait(false);
        if (response.Length < 32)
        {
            throw new NfcUnexpectedResponseException(
                $"READ_SIG returned {response.Length} byte(s), expected 32.", response);
        }

        return response.Span[..32].ToArray();
    }

    /// <summary>Authenticates with <c>PWD_AUTH</c>; a wrong password yields a failed result.</summary>
    public async Task<Ntag21xAuthenticationResult> AuthenticateAsync(
        ReadOnlyMemory<byte> password,
        CancellationToken cancellationToken = default)
    {
        if (password.Length != 4)
        {
            throw new ArgumentException("NTAG21x passwords are exactly four bytes.", nameof(password));
        }

        var command = new byte[5];
        command[0] = Ntag21xCommands.PasswordAuth;
        password.Span.CopyTo(command.AsSpan(1));

        try
        {
            var response = await ExchangeAsync(command, expectCrc: true, cancellationToken).ConfigureAwait(false);
            if (response.Length < 2)
            {
                return Ntag21xAuthenticationResult.Failed;
            }

            var pack = (ushort)(response.Span[0] | (response.Span[1] << 8));
            return new Ntag21xAuthenticationResult(true, pack);
        }
        catch (NfcProtocolException)
        {
            return Ntag21xAuthenticationResult.Failed;
        }
    }

    /// <summary>Creates the NDEF view over this tag, formatting the container if needed.</summary>
    public async Task<NdefTag> GetNdefTagAsync(bool formatIfEmpty = true, CancellationToken cancellationToken = default)
    {
        var ndefTag = new NdefTag(new Ntag21xNdefMemory(this));
        if (formatIfEmpty)
        {
            var header = await ReadAbsoluteAsync(
                    Ntag21xProfile.CapabilityContainerPage * 4,
                    NdefCapabilityContainer.Size,
                    cancellationToken)
                .ConfigureAwait(false);

            if (!NdefCapabilityContainer.TryParse(header, out _))
            {
                await FormatNdefAsync(cancellationToken).ConfigureAwait(false);
                ndefTag.InvalidateCache();
            }
        }

        return ndefTag;
    }

    /// <summary>Writes a fresh, writable capability container.</summary>
    public async Task FormatNdefAsync(CancellationToken cancellationToken = default)
    {
        var container = NdefCapabilityContainer.Create(Profile.NdefCapacity);
        await WritePageAsync(
                Ntag21xProfile.CapabilityContainerPage, container.ToByteArray(), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Marks the NDEF container read-only. This cannot be undone.
    /// </summary>
    /// <remarks>
    /// Only the capability container access byte is switched to read-only, which is
    /// what the NDEF layer observes. Permanently locking every user page additionally
    /// requires the variant specific static/dynamic lock bytes; that is a separate,
    /// even more destructive operation and is intentionally not performed implicitly.
    /// </remarks>
    public Task MakeReadOnlyAsync(CancellationToken cancellationToken = default)
    {
        var container = NdefCapabilityContainer.Create(Profile.NdefCapacity, writable: false);
        return WritePageAsync(
            Ntag21xProfile.CapabilityContainerPage, container.ToByteArray(), cancellationToken);
    }

    private static async Task<Ntag21xVersion> ReadVersionCoreAsync(
        INfcTransceiver transceiver,
        CancellationToken cancellationToken)
    {
        var command = new byte[] { Ntag21xCommands.GetVersion };
        var frame = transceiver.CrcHandling == NfcCrcHandling.None
            ? Crc16.WithCrcA(command)
            : command;

        var response = await transceiver.TransceiveAsync(frame, cancellationToken).ConfigureAwait(false);
        var payload = Normalize(transceiver, response);
        return Ntag21xVersion.Parse(payload);
    }

    private async Task<byte[]> ReadPagesCoreAsync(
        int startPage,
        int pageCount,
        CancellationToken cancellationToken)
    {
        if (pageCount == 0)
        {
            return [];
        }

        var result = new byte[pageCount * 4];
        var page = startPage;

        while (page < startPage + pageCount)
        {
            var pagesLeft = startPage + pageCount - page;
            var pagesThisRound = Math.Min(4, pagesLeft);

            var command = new byte[] { Ntag21xCommands.Read, (byte)page };
            var response = await ExchangeAsync(command, expectCrc: true, cancellationToken)
                .ConfigureAwait(false);

            if (response.Length < pagesThisRound * 4)
            {
                throw new NfcUnexpectedResponseException(
                    $"READ returned {response.Length} byte(s) for {pagesThisRound} page(s).", response);
            }

            response.Span[..(pagesThisRound * 4)].CopyTo(result.AsSpan((page - startPage) * 4));
            page += pagesThisRound;
        }

        return result;
    }

    private async Task<ReadOnlyMemory<byte>> ExchangeAsync(
        ReadOnlyMemory<byte> command,
        bool expectCrc,
        CancellationToken cancellationToken)
    {
        var callerSuppliesCrc = _transceiver.CrcHandling == NfcCrcHandling.None;
        var frame = callerSuppliesCrc ? Crc16.WithCrcA(command.Span) : command.ToArray();

        var response = await _transceiver.TransceiveAsync(frame, cancellationToken).ConfigureAwait(false);
        if (response.Length == 0)
        {
            if (!expectCrc && !callerSuppliesCrc)
            {
                return response;
            }

            throw new NfcUnexpectedResponseException("Tag returned no data.", response);
        }

        if (!callerSuppliesCrc)
        {
            return response;
        }

        if (expectCrc)
        {
            if (Crc16.TryStripA(response, out var payload))
            {
                return payload.ToArray();
            }

            // A four bit NAK arrives without a CRC trailer.
            throw new NfcUnexpectedResponseException(
                $"NTAG21x command failed (NAK 0x{response[0]:X2}).", response);
        }

        return response;
    }

    private static ReadOnlySpan<byte> Normalize(INfcTransceiver transceiver, byte[] response)
    {
        if (transceiver.CrcHandling == NfcCrcHandling.Transparent)
        {
            return response;
        }

        if (!Crc16.TryStripA(response, out var payload))
        {
            throw new NfcUnexpectedResponseException("Response CRC is invalid.", response);
        }

        return payload;
    }

    private void GuardUserRange(int offset, int count)
    {
        if (offset < 0 || count < 0 || offset > Profile.UserMemorySize || count > Profile.UserMemorySize - offset)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offset), offset, $"Range {offset}+{count} exceeds the {Profile.UserMemorySize} byte user memory.");
        }
    }
}
