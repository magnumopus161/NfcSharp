using CsCheck;

namespace NfcSharp.PropertyBased.Tests;

/// <summary>
/// Properties of <see cref="NfcUid"/>. The value object must survive a trip through its
/// hexadecimal string form for every length, including the empty UID.
/// </summary>
public sealed class NfcUidProperties
{
    private static readonly Gen<byte[]> UidBytes = Gen.Byte.Array[0, 10];

    [Fact]
    public void ToString_round_trips_through_hex() =>
        UidBytes.Sample(bytes =>
        {
            var uid = new NfcUid(bytes);
            return new NfcUid(Hex.Decode(uid.ToString())) == uid
                && uid.Length == bytes.Length
                && uid.IsEmpty == (bytes.Length == 0);
        });

    [Fact]
    public void Equality_matches_the_underlying_bytes() =>
        (from left in UidBytes
         from right in UidBytes
         select (left, right))
        .Sample(pair =>
        {
            var a = new NfcUid(pair.left);
            var b = new NfcUid(pair.right);
            var same = pair.left.AsSpan().SequenceEqual(pair.right);
            return (a == b) == same
                && (a != b) == !same
                && (!same || a.GetHashCode() == b.GetHashCode());
        });
}
