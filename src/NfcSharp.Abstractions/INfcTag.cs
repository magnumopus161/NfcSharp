using System.Diagnostics.CodeAnalysis;

namespace NfcSharp;

/// <summary>
/// A discovered contactless tag.
/// </summary>
/// <remarks>
/// The interface intentionally exposes only what every platform can provide: identity,
/// a technology bitmap and a capability lookup. Optional features (raw transceive,
/// NDEF, ISO 7816, ISO 15693) are exposed as separate capability objects so that a
/// platform never has to throw <see cref="NotImplementedException"/> for features it
/// cannot support. Capabilities are resolved through the generic
/// <see cref="TryGetCapability{T}"/> only; there is deliberately no
/// <see cref="Type"/>-based overload, because a statically known capability set is what
/// lets the trimmer and the native AOT compiler keep the implementations.
/// </remarks>
public interface INfcTag
{
    /// <summary>The tag UID / serial number. May be empty on platforms that hide it.</summary>
    NfcUid Uid { get; }

    /// <summary>The technologies reported by the platform.</summary>
    NfcTechnology Technologies { get; }

    /// <summary>Platform specific tag description, useful for diagnostics only.</summary>
    string? PlatformTagType { get; }

    /// <summary>
    /// Gets an optional capability implementation, for example <see cref="INfcTransceiver"/>.
    /// </summary>
    bool TryGetCapability<T>([NotNullWhen(true)] out T? capability)
        where T : class;
}

/// <summary>Convenience accessors for <see cref="INfcTag"/> capabilities.</summary>
public static class NfcTagExtensions
{
    /// <summary>Returns the raw transceiver when the tag supports raw frames.</summary>
    public static INfcTransceiver? GetTransceiver(this INfcTag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        return tag.TryGetCapability<INfcTransceiver>(out var transceiver) ? transceiver : null;
    }

    /// <summary>Returns the raw transceiver or throws <see cref="NfcUnsupportedException"/>.</summary>
    public static INfcTransceiver RequireTransceiver(this INfcTag tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        return tag.GetTransceiver()
            ?? throw new NfcUnsupportedException(
                $"Tag {tag.Uid} does not expose raw transceive ({tag.PlatformTagType ?? "unknown"}).");
    }

    /// <summary>Returns the capability or throws <see cref="NfcUnsupportedException"/>.</summary>
    public static T RequireCapability<T>(this INfcTag tag)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(tag);
        return tag.TryGetCapability<T>(out var capability)
            ? capability
            : throw new NfcUnsupportedException(
                $"Tag {tag.Uid} does not support {typeof(T).Name} ({tag.PlatformTagType ?? "unknown"}).");
    }

    /// <summary>True when the tag reports the given technology.</summary>
    public static bool HasTechnology(this INfcTag tag, NfcTechnology technology)
    {
        ArgumentNullException.ThrowIfNull(tag);
        return (tag.Technologies & technology) == technology;
    }
}
