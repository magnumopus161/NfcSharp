using System.Text;
using NfcSharp.Ndef;

namespace NfcSharp.Ndef.Tests;

public class NdefMessageBuilderTests
{
    [Fact]
    public void Builds_records_in_insertion_order()
    {
        var message = new NdefMessageBuilder()
            .AddText("first", "en")
            .AddUri("https://example.com")
            .AddEmpty()
            .Build();

        Assert.Equal(3, message.Count);
        Assert.Equal(NdefTnf.WellKnown, message.Records[0].Tnf);
        Assert.Equal(NdefTnf.WellKnown, message.Records[1].Tnf);
        Assert.True(message.Records[2].IsEmpty);
    }

    [Fact]
    public void Convenience_methods_match_the_record_factories()
    {
        var built = new NdefMessageBuilder()
            .AddText("hello")
            .AddUri("https://example.com/x")
            .AddMimeText("""{"n":1}""", "application/json")
            .AddExternal("com.example:thing", new byte[] { 1 })
            .Build();

        var expected = new NdefMessage(
            NdefRecord.CreateText("hello"),
            NdefRecord.CreateUri("https://example.com/x"),
            NdefRecord.CreateMimeText("""{"n":1}""", "application/json"),
            NdefRecord.CreateExternal("com.example:thing", new byte[] { 1 }));

        Assert.Equal(expected, built);
    }

    [Fact]
    public void Build_without_records_throws()
    {
        Assert.Throws<ArgumentException>(() => new NdefMessageBuilder().Build());
    }

    [Fact]
    public void AddRange_snapshots_the_source_sequence()
    {
        var source = new List<NdefRecord> { NdefRecord.CreateText("a") };
        var builder = new NdefMessageBuilder().AddRange(source);

        source.Add(NdefRecord.CreateText("b"));

        Assert.Equal(1, builder.Count);
        Assert.Single(builder.Build().Records);
    }

    [Fact]
    public void Builder_can_be_reused_without_changing_earlier_messages()
    {
        var builder = new NdefMessageBuilder();
        builder.AddText("first");
        var first = builder.Build();

        builder.AddText("second");
        var second = builder.Build();

        Assert.Single(first.Records);
        Assert.Equal(2, second.Count);
    }

    [Fact]
    public void Invalid_records_are_rejected_at_the_step_that_adds_them()
    {
        var builder = new NdefMessageBuilder();

        Assert.Throws<ArgumentException>(() => builder.AddText("x", new string('a', 64)));
        Assert.Equal(0, builder.Count);
    }

    [Fact]
    public void AddRange_rejects_null_elements_eagerly_without_partial_mutation()
    {
        var builder = new NdefMessageBuilder().AddText("first");

        Assert.ThrowsAny<ArgumentException>(() =>
            builder.AddRange([NdefRecord.CreateText("second"), null!]));
        Assert.Equal(1, builder.Count);
    }
}

public class NdefRecordBuilderTests
{
    [Fact]
    public void Builds_a_record_equivalent_to_the_constructor()
    {
        var type = Encoding.ASCII.GetBytes("com.example:thing");

        var record = new NdefRecordBuilder()
            .WithTnf(NdefTnf.ExternalType)
            .WithType(type)
            .WithId(new byte[] { 7 })
            .WithPayload(new byte[] { 1, 2, 3 })
            .Build();

        Assert.Equal(
            new NdefRecord(NdefTnf.ExternalType, type, new byte[] { 1, 2, 3 }, new byte[] { 7 }),
            record);
    }

    [Fact]
    public void WithType_encodes_ascii()
    {
        var record = new NdefRecordBuilder()
            .WithTnf(NdefTnf.MediaType)
            .WithType("text/plain")
            .Build();

        Assert.Equal("text/plain", Encoding.ASCII.GetString(record.Type.Span));
    }

    [Fact]
    public void Build_validates_the_combination()
    {
        var builder = new NdefRecordBuilder().WithTnf(NdefTnf.WellKnown);

        Assert.Throws<ArgumentException>(() => builder.Build());
    }

    [Fact]
    public void WithType_rejects_non_ascii()
    {
        Assert.Throws<ArgumentException>(() => new NdefRecordBuilder().WithType("text/\u00E9"));
    }
}

public class ImmutabilityTests
{
    [Fact]
    public void NdefRecord_copies_its_input_buffers()
    {
        var type = new byte[] { 0x58 };
        var payload = new byte[] { 1, 2, 3 };
        var id = new byte[] { 9 };

        var record = new NdefRecord(NdefTnf.Unknown, type, payload, id);
        type[0] = 0xFF;
        payload[0] = 0xFF;
        id[0] = 0xFF;

        Assert.Equal(new byte[] { 0x58 }, record.Type.ToArray());
        Assert.Equal(new byte[] { 1, 2, 3 }, record.Payload.ToArray());
        Assert.Equal(new byte[] { 9 }, record.Id.ToArray());
    }

    [Fact]
    public void Changes_to_a_builder_do_not_leak_into_read_only_views()
    {
        var builder = new NdefMessageBuilder().AddText("one");
        IReadOnlyList<NdefRecord> snapshot = builder.Records;

        builder.AddText("two");

        Assert.Single(snapshot);
        Assert.Equal(2, builder.Count);
    }
}
