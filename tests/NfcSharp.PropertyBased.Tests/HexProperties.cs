using CsCheck;

namespace NfcSharp.PropertyBased.Tests;

/// <summary>
/// Properties of <see cref="Hex"/>. The encoding is the canonical uppercase form and the
/// decoder is the inverse for any byte string, with separators and case ignored.
/// </summary>
public sealed class HexProperties
{
    [Fact]
    public void Decode_of_encode_returns_the_original_bytes() =>
        Generators.Bytes.Sample(bytes =>
            Hex.Decode(Hex.Encode(bytes)).AsSpan().SequenceEqual(bytes));

    [Fact]
    public void Encoding_is_uppercase_and_twice_as_long() =>
        Generators.Bytes.Sample(bytes =>
        {
            var text = Hex.Encode(bytes);
            return text.Length == bytes.Length * 2
                && text.All(static c => c is >= '0' and <= '9' or >= 'A' and <= 'F');
        });

    [Fact]
    public void Separators_are_ignored() =>
        Generators.Bytes.Sample(bytes =>
        {
            var compact = Hex.Encode(bytes);
            var separated = string.Join(':', compact.Chunk(2).Select(static pair => new string(pair)));
            return Hex.Decode(separated).AsSpan().SequenceEqual(bytes);
        });

    [Fact]
    public void Decoding_is_case_insensitive() =>
        Generators.Bytes.Sample(bytes =>
        {
            var text = Hex.Encode(bytes);
            return Hex.Decode(text.ToLowerInvariant()).AsSpan().SequenceEqual(bytes);
        });

    [Fact]
    public void An_odd_number_of_digits_is_rejected() =>
        Generators.Bytes.Sample(bytes => !Hex.TryDecode(Hex.Encode(bytes) + "A", out _));

    [Fact]
    public void A_non_hexadecimal_character_is_rejected() =>
        Generators.Bytes.Sample(bytes =>
        {
            var text = Hex.Encode(bytes);
            return !Hex.TryDecode("G" + text, out _)
                && !Hex.TryDecode(text + "G", out _);
        });

    [Fact]
    public void Null_input_is_rejected_by_TryDecode()
    {
        Assert.False(Hex.TryDecode(null, out var bytes));
        Assert.Empty(bytes);
    }
}
