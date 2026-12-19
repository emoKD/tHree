using System.Collections.Generic;
using Steven.Core.Face;
using Steven.Core.State;

namespace Steven.Core.Protocol
{
    /// <summary>Wire constants. Must match protocol/schema/steven-protocol.v1.schema.json.</summary>
    public static class MessageType
    {
        public const string Hello = "hello";
        public const string Ping = "ping";
        public const string Pong = "pong";
        public const string StateSet = "state.set";
        public const string StateChanged = "state.changed";
        public const string ExpressionSet = "expression.set";
        public const string GazeSet = "gaze.set";
        public const string SpeechBegin = "speech.begin";
        public const string SpeechVisemes = "speech.visemes";
        public const string SpeechAmplitude = "speech.amplitude";
        public const string SpeechClock = "speech.clock";
        public const string SpeechEnd = "speech.end";
        public const string Metrics = "metrics";
        public const string Error = "error";
    }

    public enum ErrorCode { BadMessage, UnsupportedVersion, UnknownType, InvalidPayload, Unauthorized, Internal }
    public enum PeerRole { Host, Runtime }
    public enum Platform { Windows, Android, Editor, Linux, Other }
    public enum GazeTarget { User, Idle, Aside, Down, Point }
    public enum SpeechEndReason { Completed, Interrupted, Failed }
    public enum QualityTier { Low, Medium, High }

    /// <summary>Bidirectional enum &lt;-&gt; wire-string tables.</summary>
    public static class Wire
    {
        public static readonly WireMap<AvatarState> State = new WireMap<AvatarState>(
            (AvatarState.Idle, "idle"), (AvatarState.Listening, "listening"), (AvatarState.Thinking, "thinking"),
            (AvatarState.Speaking, "speaking"), (AvatarState.Attention, "attention"));

        public static readonly WireMap<StateChangeCause> Cause = new WireMap<StateChangeCause>(
            (StateChangeCause.Command, "command"), (StateChangeCause.AttentionComplete, "attention_complete"),
            (StateChangeCause.HostLost, "host_lost"));

        public static readonly WireMap<ExpressionId> Expression = new WireMap<ExpressionId>(
            (ExpressionId.Neutral, "neutral"), (ExpressionId.Happy, "happy"), (ExpressionId.Amused, "amused"),
            (ExpressionId.Concerned, "concerned"), (ExpressionId.Curious, "curious"), (ExpressionId.Focused, "focused"),
            (ExpressionId.Surprised, "surprised"), (ExpressionId.Apologetic, "apologetic"));

        public static readonly WireMap<Viseme> Viseme = new WireMap<Viseme>(
            (Face.Viseme.Sil, "sil"), (Face.Viseme.PP, "pp"), (Face.Viseme.FF, "ff"), (Face.Viseme.TH, "th"),
            (Face.Viseme.DD, "dd"), (Face.Viseme.KK, "kk"), (Face.Viseme.CH, "ch"), (Face.Viseme.SS, "ss"),
            (Face.Viseme.NN, "nn"), (Face.Viseme.RR, "rr"), (Face.Viseme.AA, "aa"), (Face.Viseme.E, "e"),
            (Face.Viseme.IH, "ih"), (Face.Viseme.OH, "oh"), (Face.Viseme.OU, "ou"));

        public static readonly WireMap<ErrorCode> Error = new WireMap<ErrorCode>(
            (ErrorCode.BadMessage, "bad_message"), (ErrorCode.UnsupportedVersion, "unsupported_version"),
            (ErrorCode.UnknownType, "unknown_type"), (ErrorCode.InvalidPayload, "invalid_payload"),
            (ErrorCode.Unauthorized, "unauthorized"), (ErrorCode.Internal, "internal"));

        public static readonly WireMap<PeerRole> Role = new WireMap<PeerRole>((PeerRole.Host, "host"), (PeerRole.Runtime, "runtime"));

        public static readonly WireMap<Platform> Platform = new WireMap<Platform>(
            (Protocol.Platform.Windows, "windows"), (Protocol.Platform.Android, "android"), (Protocol.Platform.Editor, "editor"),
            (Protocol.Platform.Linux, "linux"), (Protocol.Platform.Other, "other"));

        public static readonly WireMap<GazeTarget> Gaze = new WireMap<GazeTarget>(
            (GazeTarget.User, "user"), (GazeTarget.Idle, "idle"), (GazeTarget.Aside, "aside"),
            (GazeTarget.Down, "down"), (GazeTarget.Point, "point"));

        public static readonly WireMap<SpeechEndReason> EndReason = new WireMap<SpeechEndReason>(
            (SpeechEndReason.Completed, "completed"), (SpeechEndReason.Interrupted, "interrupted"), (SpeechEndReason.Failed, "failed"));

        public static readonly WireMap<QualityTier> Quality = new WireMap<QualityTier>(
            (QualityTier.Low, "low"), (QualityTier.Medium, "medium"), (QualityTier.High, "high"));

        public static readonly HashSet<string> Capabilities = new HashSet<string> { "visemes", "amplitude", "gaze", "metrics" };
    }

    public sealed class WireMap<T>
    {
        private readonly Dictionary<T, string> _toWire = new Dictionary<T, string>();
        private readonly Dictionary<string, T> _fromWire = new Dictionary<string, T>();

        public WireMap(params (T value, string wire)[] pairs)
        {
            foreach (var (value, wire) in pairs)
            {
                _toWire.Add(value, wire);
                _fromWire.Add(wire, value);
            }
        }

        public string ToWire(T value) => _toWire[value];
        public bool TryParse(string wire, out T value) => _fromWire.TryGetValue(wire, out value);
    }

    // ---- Envelope & payloads -------------------------------------------------------------------

    public sealed class Envelope
    {
        public const int ProtocolVersion = 1;

        public string Id;
        public string Type;
        public long Ts;
        public string Corr;     // null when absent
        public IPayload Payload;
    }

    /// <summary>Marker for typed payloads.</summary>
    public interface IPayload { }

    public sealed class EmptyPayload : IPayload { public static readonly EmptyPayload Instance = new EmptyPayload(); }

    public sealed class HelloPayload : IPayload
    {
        public PeerRole Role;
        public int[] ProtocolVersions;
        public string App;
        public Platform Platform;
        public string[] Capabilities = new string[0];
        public string Token; // null when absent
    }

    public sealed class StateSetPayload : IPayload { public AvatarState State; public string Reason; }

    public sealed class StateChangedPayload : IPayload { public AvatarState From; public AvatarState To; public StateChangeCause Cause; }

    public sealed class ExpressionSetPayload : IPayload
    {
        public ExpressionId Expression;
        public float Intensity = 1f;
        public int FadeMs = 250;
        public int HoldMs; // 0 = hold until replaced
    }

    public sealed class GazeSetPayload : IPayload { public GazeTarget Target; public float X; public float Y; }

    public sealed class SpeechBeginPayload : IPayload { public string UtteranceId; public long? DurationMs; }

    public struct VisemeCue { public long T; public Viseme V; public float W; }

    public sealed class SpeechVisemesPayload : IPayload { public string UtteranceId; public VisemeCue[] Cues; }

    public sealed class SpeechAmplitudePayload : IPayload { public string UtteranceId; public long StartMs; public int FrameMs; public float[] Values; }

    public sealed class SpeechClockPayload : IPayload { public string UtteranceId; public long PositionMs; }

    public sealed class SpeechEndPayload : IPayload { public string UtteranceId; public SpeechEndReason Reason; }

    public sealed class MetricsPayload : IPayload
    {
        public float Fps; public float FrameMsP50; public float FrameMsP95; public AvatarState State; public QualityTier? Quality;
    }

    public sealed class ErrorPayload : IPayload { public ErrorCode Code; public string Message; public string RefId; }
}
