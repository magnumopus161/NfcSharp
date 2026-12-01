using System.Diagnostics.CodeAnalysis;
using NfcSharp.Ndef;
using NfcSharp.Protocols;
using NfcSharp.Tags.Ntag21x;

namespace NfcSharp.Testing;

/// <summary>
/// An in-memory NTAG21x emulator that speaks the real command set (READ, WRITE,
/// GET_VERSION, PWD_AUTH, READ_CNT, READ_SIG), including CRC handling.
/// </summary>
/// <remarks>
/// This is the workhorse of the test suite: it lets the entire stack
/// (<c>Ntag21xTag</c> to <c>NdefTag</c> to NDEF records) run without a phone or a tag.
/// </remarks>
public sealed class FakeNtag21xTag : INfcTag, INfcTransceiver
{
    private static readonly byte[] DefaultUid = [0x04, 0xA1, 0xB2, 0xC3, 0xD4, 0xE5, 0x80];

    private readonly byte[] _memory;
    private readonly Dictionary<byte, uint> _counters = new();
    private readonly byte[]? _password;
    private readonly ushort _pack;
    private byte[] _signature;
    private NdefTag? _ndefTag;

    public FakeNtag21xTag(
        Ntag21xVariant variant = Ntag21xVariant.Ntag213,
        ReadOnlySpan<byte> uid = default,
        bool formatNdef = true,
        ReadOnlySpan<byte> password = default,
        ushort pack = 0x1A2B)
    {
        Profile = Ntag21xProfile.For(variant);
        if (Profile.Variant == Ntag21xVariant.Unknown)
        {
            throw new ArgumentException("A known NTAG21x variant is required.", nameof(variant));
        }

        var uidBytes = uid.IsEmpty ? DefaultUid : uid.ToArray();
        if (uidBytes.Length != 7)
        {
            throw new ArgumentException("NTAG21x UIDs are seven bytes.", nameof(uid));
        }

        Uid = new NfcUid(uidBytes);
        _password = password.IsEmpty ? null : password.ToArray();
        if (_password is { Length: not 4 })
        {
            throw new ArgumentException("Passwords are four bytes.", nameof(password));
        }

        _pack = pack;
        _signature = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
        _memory = new byte[Profile.TotalPages * 4];

        // Page 0: SN0..SN2, BCC0; Page 1: SN3..SN6; Page 2: BCC1, internal, static lock bytes.
        uidBytes.AsSpan(0, 3).CopyTo(_memory.AsSpan(0, 3));
        _memory[3] = (byte)(0x88 ^ uidBytes[0] ^ uidBytes[1] ^ uidBytes[2]);
        uidBytes.AsSpan(3, 4).CopyTo(_memory.AsSpan(4, 4));
        _memory[8] = (byte)(uidBytes[3] ^ uidBytes[4] ^ uidBytes[5] ^ uidBytes[6]);
        _memory[9] = 0x48;
        _memory[10] = 0x00;
        _memory[11] = 0x00;

        if (formatNdef)
        {
            NdefCapabilityContainer.Create(Profile.NdefCapacity)
                .ToByteArray()
                .CopyTo(_memory, Ntag21xProfile.CapabilityContainerPage * 4);
        }

        // Config pages: CFG0 (AUTH0 at byte 3), CFG1, PWD, PACK.
        var config = Profile.ConfigPage * 4;
        _memory[config + 3] = _password is null ? (byte)0xFF : (byte)0x04;
        if (_password is not null)
        {
            _password.CopyTo(_memory.AsSpan(config + 8, 4));
        }
        else
        {
            _memory[config + 8] = 0xFF;
            _memory[config + 9] = 0xFF;
            _memory[config + 10] = 0xFF;
            _memory[config + 11] = 0xFF;
        }

        _memory[config + 12] = (byte)(_pack & 0xFF);
        _memory[config + 13] = (byte)(_pack >> 8);

        Driver = new Ntag21xTag(Uid, Profile, this);
    }

    public NfcUid Uid { get; }

    public NfcTechnology Technologies =>
        NfcTechnology.NfcA | NfcTechnology.MifareUltralight | NfcTechnology.Ndef;

    public string? PlatformTagType => $"FakeNtag21x ({Profile.Variant})";

    /// <summary>Controls whether frames carry an explicit CRC (NTAG default is yes).</summary>
    public NfcCrcHandling CrcHandling { get; set; } = NfcCrcHandling.None;

    public Ntag21xProfile Profile { get; }

    /// <summary>A driver bound to this emulator.</summary>
    public Ntag21xTag Driver { get; }

    public bool Authenticated { get; private set; }

    public bool TryGetCapability<T>([NotNullWhen(true)] out T? capability)
        where T : class
    {
        if (this is T self)
        {
            capability = self;
            return true;
        }

        if (typeof(T) == typeof(INdefTag))
        {
            _ndefTag ??= new NdefTag(new Ntag21xNdefMemory(Driver));
            capability = (T)(object)_ndefTag;
            return true;
        }

        capability = null;
        return false;
    }

    /// <summary>Overrides the 32 byte ECC signature returned by <c>READ_SIG</c>.</summary>
    public void SetSignature(ReadOnlySpan<byte> signature)
    {
        if (signature.Length != 32)
        {
            throw new ArgumentException("Signatures are 32 bytes.", nameof(signature));
        }

        _signature = signature.ToArray();
    }

    /// <summary>Sets a counter value returned by <c>READ_CNT</c>.</summary>
    public void SetCounter(byte address, uint value) => _counters[address] = value;

    /// <summary>Returns a copy of the raw tag memory.</summary>
    public byte[] Snapshot() => (byte[])_memory.Clone();

    /// <summary>Directly patches tag memory (no protocol, no CRC).</summary>
    public void PatchMemory(int offset, ReadOnlySpan<byte> data) => data.CopyTo(_memory.AsSpan(offset));

    public Task<byte[]> TransceiveAsync(
        ReadOnlyMemory<byte> frame,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Execute(frame.Span));
    }

    private byte[] Execute(ReadOnlySpan<byte> frame)
    {
        ReadOnlySpan<byte> command;
        if (CrcHandling == NfcCrcHandling.None)
        {
            if (!Crc16.TryStripA(frame, out command))
            {
                return Nak();
            }
        }
        else
        {
            command = frame;
        }

        if (command.IsEmpty)
        {
            return Nak();
        }

        return command[0] switch
        {
            Ntag21xCommands.GetVersion => Respond(VersionBytes()),
            Ntag21xCommands.Read => Read(command),
            Ntag21xCommands.Write => Write(command),
            Ntag21xCommands.ReadCounter => ReadCounter(command),
            Ntag21xCommands.PasswordAuth => PasswordAuth(command),
            Ntag21xCommands.ReadSignature => ReadSignature(command),
            _ => Nak(),
        };
    }

    private byte[] Read(ReadOnlySpan<byte> command)
    {
        if (command.Length < 2 || command[1] >= Profile.TotalPages)
        {
            return Nak();
        }

        var start = command[1] * 4;
        var response = new byte[16];
        for (var i = 0; i < response.Length; i++)
        {
            var index = start + i;
            response[i] = index < _memory.Length ? _memory[index] : (byte)0x00;
        }

        return Respond(response);
    }

    private byte[] Write(ReadOnlySpan<byte> command)
    {
        if (command.Length < 6)
        {
            return Nak();
        }

        var page = command[1];
        if (page < Ntag21xProfile.CapabilityContainerPage || page >= Profile.TotalPages)
        {
            return Nak();
        }

        var auth0 = _memory[(Profile.ConfigPage * 4) + 3];
        if (_password is not null && !Authenticated && page >= auth0)
        {
            return Nak();
        }

        var offset = page * 4;
        var data = command.Slice(2, 4);
        if (page == Ntag21xProfile.CapabilityContainerPage)
        {
            // Page 3 (CC) is one-time-programmable: bits can transition 0 -> 1 only.
            for (var i = 0; i < 4; i++)
            {
                _memory[offset + i] |= data[i];
            }
        }
        else
        {
            data.CopyTo(_memory.AsSpan(offset));
        }

        return [Ntag21xCommands.Ack];
    }

    private byte[] ReadCounter(ReadOnlySpan<byte> command)
    {
        if (command.Length < 2)
        {
            return Nak();
        }

        var value = _counters.TryGetValue(command[1], out var stored) ? stored : 0u;
        return Respond(Ntag21xCounter.Encode(value));
    }

    private byte[] PasswordAuth(ReadOnlySpan<byte> command)
    {
        if (command.Length < 5)
        {
            return Nak();
        }

        var supplied = command.Slice(1, 4);
        if (_password is not null && !supplied.SequenceEqual(_password))
        {
            return Nak();
        }

        Authenticated = true;
        return Respond([(byte)(_pack & 0xFF), (byte)(_pack >> 8)]);
    }

    private byte[] ReadSignature(ReadOnlySpan<byte> command)
    {
        if (command.Length < 2 || command[1] != 0x00)
        {
            return Nak();
        }

        return Respond(_signature);
    }

    private byte[] VersionBytes()
    {
        var storage = Profile.Variant switch
        {
            Ntag21xVariant.Ntag213 => (byte)0x0F,
            Ntag21xVariant.Ntag215 => (byte)0x11,
            Ntag21xVariant.Ntag216 => (byte)0x13,
            _ => (byte)0x00,
        };

        return [0x00, 0x04, 0x04, 0x02, 0x01, 0x00, storage, 0x03];
    }

    private byte[] Respond(ReadOnlySpan<byte> payload)
        => CrcHandling == NfcCrcHandling.None ? Crc16.WithCrcA(payload) : payload.ToArray();

    private static byte[] Nak() => [0x00];
}
