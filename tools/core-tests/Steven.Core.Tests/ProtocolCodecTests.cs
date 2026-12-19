using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Steven.Core.Protocol;
using Steven.Core.State;
using Xunit;

/// <summary>
/// Runs the C# codec over the same shared examples the Python schema test uses,
/// so the runtime and the JSON Schema cannot silently disagree.
/// </summary>
public class ProtocolCodecTests
{
    private static string ExamplesDir([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "../../../protocol/examples"));

    public static IEnumerable<object[]> Valid() => Directory.GetFiles(Path.Combine(ExamplesDir(), "valid"), "*.json").Select(f => new object[] { Path.GetFileName(f) });
    public static IEnumerable<object[]> Invalid() => Directory.GetFiles(Path.Combine(ExamplesDir(), "invalid"), "*.json").Select(f => new object[] { Path.GetFileName(f) });

    [Theory, MemberData(nameof(Valid))]
    public void ValidExamplesParseAndRoundTrip(string file)
    {
        var json = File.ReadAllText(Path.Combine(ExamplesDir(), "valid", file));
        var r = ProtocolCodec.Parse(json);
        Assert.True(r.Ok, $"{file}: {r.Code} {r.Error}");

        var again = ProtocolCodec.Parse(ProtocolCodec.Serialize(r.Message));
        Assert.True(again.Ok, $"{file} re-serialized: {again.Code} {again.Error}");
        Assert.Equal(r.Message.Type, again.Message.Type);
        Assert.Equal(r.Message.Id, again.Message.Id);
        Assert.Equal(r.Message.Corr, again.Message.Corr);
    }

    [Theory, MemberData(nameof(Invalid))]
    public void InvalidExamplesAreRejected(string file)
    {
        var r = ProtocolCodec.Parse(File.ReadAllText(Path.Combine(ExamplesDir(), "invalid", file)));
        Assert.False(r.Ok, $"{file} unexpectedly parsed");
    }

    [Theory]
    [InlineData("wrong-version.json", ErrorCode.UnsupportedVersion)]
    [InlineData("unknown-type.json", ErrorCode.UnknownType)]
    [InlineData("bad-state.json", ErrorCode.InvalidPayload)]
    [InlineData("missing-id.json", ErrorCode.BadMessage)]
    [InlineData("extra-envelope-field.json", ErrorCode.BadMessage)]
    public void RejectionCodes(string file, ErrorCode expected)
    {
        var r = ProtocolCodec.Parse(File.ReadAllText(Path.Combine(ExamplesDir(), "invalid", file)));
        Assert.Equal(expected, r.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("{\"v\":1} {}")]
    [InlineData(null)]
    public void GarbageIsBadMessageAndNeverThrows(string input)
    {
        var r = ProtocolCodec.Parse(input);
        Assert.False(r.Ok);
        Assert.Equal(ErrorCode.BadMessage, r.Code);
    }

    [Fact]
    public void TypedPayloadValues()
    {
        var r = ProtocolCodec.Parse(File.ReadAllText(Path.Combine(ExamplesDir(), "valid", "state-set-listening.json")));
        var p = Assert.IsType<StateSetPayload>(r.Message.Payload);
        Assert.Equal(AvatarState.Listening, p.State);
        Assert.Equal("wake_word", p.Reason);

        var v = ProtocolCodec.Parse(File.ReadAllText(Path.Combine(ExamplesDir(), "valid", "speech-visemes.json")));
        var cues = Assert.IsType<SpeechVisemesPayload>(v.Message.Payload).Cues;
        Assert.Equal(4, cues.Length);
        Assert.Equal(1f, cues[0].W);      // default weight
        Assert.Equal(0.8f, cues[1].W, 4);
        Assert.Equal(230, cues[3].T);
    }

    [Fact]
    public void ErrorReplyReferencesOffendingMessage()
    {
        var bad = ProtocolCodec.Parse("{\"v\":1,\"id\":\"h-99\",\"type\":\"state.set\",\"ts\":1,\"payload\":{\"state\":\"sleeping\"}}");
        var reply = ProtocolCodec.ErrorReply(bad, "r-99", 2);
        var parsed = ProtocolCodec.Parse(ProtocolCodec.Serialize(reply));
        Assert.True(parsed.Ok, parsed.Error);
        Assert.Equal("h-99", parsed.Message.Corr);
        var e = Assert.IsType<ErrorPayload>(parsed.Message.Payload);
        Assert.Equal(ErrorCode.InvalidPayload, e.Code);
        Assert.Equal("h-99", e.RefId);
    }
}
