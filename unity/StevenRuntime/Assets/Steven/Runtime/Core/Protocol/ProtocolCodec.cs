using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Steven.Core.Protocol
{
    public readonly struct ParseResult
    {
        public readonly Envelope Message;   // non-null when Ok
        public readonly ErrorCode Code;     // valid when !Ok
        public readonly string Error;       // valid when !Ok
        public readonly string RefId;       // the offending message's id, when it could be read

        public bool Ok => Message != null;

        private ParseResult(Envelope m, ErrorCode c, string e, string refId) { Message = m; Code = c; Error = e; RefId = refId; }
        internal static ParseResult Success(Envelope m) => new ParseResult(m, default, null, m.Id);
        internal static ParseResult Fail(ErrorCode c, string e, string refId) => new ParseResult(null, c, e, refId);
    }

    /// <summary>
    /// Strict v1 codec. Rejects anything protocol/schema/steven-protocol.v1.schema.json rejects
    /// (verified against protocol/examples by tools/core-tests). Never throws from Parse.
    /// </summary>
    public static class ProtocolCodec
    {
        private static readonly Regex IdPattern = new Regex("^[A-Za-z0-9._:-]{1,64}$", RegexOptions.CultureInvariant);
        private static readonly HashSet<string> EnvelopeKeys = new HashSet<string> { "v", "id", "type", "ts", "corr", "payload" };

        private sealed class ProtocolException : Exception
        {
            public readonly ErrorCode Code;
            public ProtocolException(ErrorCode code, string message) : base(message) { Code = code; }
        }

        // ---- Parse --------------------------------------------------------------------------

        public static ParseResult Parse(string json)
        {
            string refId = null;
            try
            {
                JObject root;
                try
                {
                    using (var reader = new JsonTextReader(new StringReader(json ?? "")) { DateParseHandling = DateParseHandling.None })
                    {
                        root = JToken.ReadFrom(reader) as JObject;
                        if (reader.Read()) throw Bad("trailing content after JSON object");
                    }
                }
                catch (JsonException e) { throw Bad("not valid JSON: " + e.Message); }
                if (root == null) throw Bad("message must be a JSON object");

                if (root["id"] is JValue idv && idv.Type == JTokenType.String && IdPattern.IsMatch((string)idv))
                    refId = (string)idv;

                foreach (var p in root.Properties())
                    if (!EnvelopeKeys.Contains(p.Name)) throw Bad($"unknown envelope field '{p.Name}'");

                if (!(root["v"] is JValue v) || v.Type != JTokenType.Integer) throw Bad("'v' must be an integer");
                if ((long)v != Envelope.ProtocolVersion)
                    throw new ProtocolException(ErrorCode.UnsupportedVersion, $"protocol version {(long)v} not supported (expected {Envelope.ProtocolVersion})");

                if (refId == null) throw Bad("'id' missing or invalid");

                if (!(root["type"] is JValue tv) || tv.Type != JTokenType.String) throw Bad("'type' must be a string");
                string type = (string)tv;

                if (!(root["ts"] is JValue ts) || ts.Type != JTokenType.Integer || (long)ts < 0) throw Bad("'ts' must be a non-negative integer");

                string corr = null;
                if (root.TryGetValue("corr", out var ct))
                {
                    if (!(ct is JValue cv) || cv.Type != JTokenType.String || !IdPattern.IsMatch((string)cv)) throw Bad("'corr' invalid");
                    corr = (string)cv;
                }

                if (!(root["payload"] is JObject payload)) throw Bad("'payload' must be an object");

                IPayload typed = ParsePayload(type, payload);
                if (type == MessageType.Pong && corr == null) throw Bad("'pong' requires 'corr'");

                return ParseResult.Success(new Envelope { Id = refId, Type = type, Ts = (long)ts, Corr = corr, Payload = typed });
            }
            catch (ProtocolException e) { return ParseResult.Fail(e.Code, e.Message, refId); }
            catch (Exception e) { return ParseResult.Fail(ErrorCode.Internal, e.GetType().Name + ": " + e.Message, refId); }
        }

        private static IPayload ParsePayload(string type, JObject p)
        {
            switch (type)
            {
                case MessageType.Ping:
                case MessageType.Pong:
                    Keys(p);
                    return EmptyPayload.Instance;

                case MessageType.Hello:
                {
                    Keys(p, "role", "protocolVersions", "app", "platform", "capabilities", "token");
                    var versions = Arr(p, "protocolVersions", 1, int.MaxValue).Select(t => (int)Int(t, "protocolVersions[]", 1, int.MaxValue)).ToArray();
                    if (versions.Distinct().Count() != versions.Length) throw Invalid("protocolVersions must be unique");
                    string[] caps = new string[0];
                    if (p.ContainsKey("capabilities"))
                    {
                        caps = Arr(p, "capabilities", 0, int.MaxValue).Select(t => Str(t, "capabilities[]", 1, 32)).ToArray();
                        if (caps.Any(c => !Wire.Capabilities.Contains(c))) throw Invalid("unknown capability");
                        if (caps.Distinct().Count() != caps.Length) throw Invalid("capabilities must be unique");
                    }
                    return new HelloPayload
                    {
                        Role = Enum(p, "role", Wire.Role),
                        ProtocolVersions = versions,
                        App = Str(Req(p, "app"), "app", 1, 64),
                        Platform = Enum(p, "platform", Wire.Platform),
                        Capabilities = caps,
                        Token = p.ContainsKey("token") ? Str(p["token"], "token", 16, 512) : null,
                    };
                }

                case MessageType.StateSet:
                    Keys(p, "state", "reason");
                    return new StateSetPayload
                    {
                        State = Enum(p, "state", Wire.State),
                        Reason = p.ContainsKey("reason") ? Str(p["reason"], "reason", 0, 128) : null,
                    };

                case MessageType.StateChanged:
                    Keys(p, "from", "to", "cause");
                    return new StateChangedPayload { From = Enum(p, "from", Wire.State), To = Enum(p, "to", Wire.State), Cause = Enum(p, "cause", Wire.Cause) };

                case MessageType.ExpressionSet:
                {
                    Keys(p, "expression", "intensity", "fadeMs", "holdMs");
                    var e = new ExpressionSetPayload { Expression = Enum(p, "expression", Wire.Expression) };
                    if (p.ContainsKey("intensity")) e.Intensity = (float)Num(p["intensity"], "intensity", 0, 1);
                    if (p.ContainsKey("fadeMs")) e.FadeMs = (int)Int(p["fadeMs"], "fadeMs", 0, 5000);
                    if (p.ContainsKey("holdMs")) e.HoldMs = (int)Int(p["holdMs"], "holdMs", 0, 60000);
                    return e;
                }

                case MessageType.GazeSet:
                {
                    Keys(p, "target", "x", "y");
                    var g = new GazeSetPayload { Target = Enum(p, "target", Wire.Gaze) };
                    if (p.ContainsKey("x")) g.X = (float)Num(p["x"], "x", -1, 1);
                    if (p.ContainsKey("y")) g.Y = (float)Num(p["y"], "y", -1, 1);
                    if (g.Target == GazeTarget.Point && (!p.ContainsKey("x") || !p.ContainsKey("y"))) throw Invalid("target 'point' requires x and y");
                    return g;
                }

                case MessageType.SpeechBegin:
                    Keys(p, "utteranceId", "durationMs");
                    return new SpeechBeginPayload
                    {
                        UtteranceId = Id(p, "utteranceId"),
                        DurationMs = p.ContainsKey("durationMs") ? Int(p["durationMs"], "durationMs", 0, long.MaxValue) : (long?)null,
                    };

                case MessageType.SpeechVisemes:
                    Keys(p, "utteranceId", "cues");
                    return new SpeechVisemesPayload
                    {
                        UtteranceId = Id(p, "utteranceId"),
                        Cues = Arr(p, "cues", 1, 2000).Select(ParseCue).ToArray(),
                    };

                case MessageType.SpeechAmplitude:
                    Keys(p, "utteranceId", "startMs", "frameMs", "values");
                    return new SpeechAmplitudePayload
                    {
                        UtteranceId = Id(p, "utteranceId"),
                        StartMs = Int(Req(p, "startMs"), "startMs", 0, long.MaxValue),
                        FrameMs = (int)Int(Req(p, "frameMs"), "frameMs", 5, 100),
                        Values = Arr(p, "values", 1, 2000).Select(t => (float)Num(t, "values[]", 0, 1)).ToArray(),
                    };

                case MessageType.SpeechClock:
                    Keys(p, "utteranceId", "positionMs");
                    return new SpeechClockPayload { UtteranceId = Id(p, "utteranceId"), PositionMs = Int(Req(p, "positionMs"), "positionMs", 0, long.MaxValue) };

                case MessageType.SpeechEnd:
                    Keys(p, "utteranceId", "reason");
                    return new SpeechEndPayload { UtteranceId = Id(p, "utteranceId"), Reason = Enum(p, "reason", Wire.EndReason) };

                case MessageType.Metrics:
                    Keys(p, "fps", "frameMsP50", "frameMsP95", "state", "quality");
                    return new MetricsPayload
                    {
                        Fps = (float)Num(Req(p, "fps"), "fps", 0, double.MaxValue),
                        FrameMsP50 = (float)Num(Req(p, "frameMsP50"), "frameMsP50", 0, double.MaxValue),
                        FrameMsP95 = (float)Num(Req(p, "frameMsP95"), "frameMsP95", 0, double.MaxValue),
                        State = Enum(p, "state", Wire.State),
                        Quality = p.ContainsKey("quality") ? Enum(p, "quality", Wire.Quality) : (QualityTier?)null,
                    };

                case MessageType.Error:
                    Keys(p, "code", "message", "refId");
                    return new ErrorPayload
                    {
                        Code = Enum(p, "code", Wire.Error),
                        Message = Str(Req(p, "message"), "message", 0, 512),
                        RefId = p.ContainsKey("refId") ? Id(p, "refId") : null,
                    };

                default:
                    throw new ProtocolException(ErrorCode.UnknownType, $"unknown message type '{type}'");
            }
        }

        private static VisemeCue ParseCue(JToken t)
        {
            if (!(t is JObject c)) throw Invalid("cue must be an object");
            Keys(c, "t", "v", "w");
            return new VisemeCue
            {
                T = Int(Req(c, "t"), "t", 0, long.MaxValue),
                V = Enum(c, "v", Wire.Viseme),
                W = c.ContainsKey("w") ? (float)Num(c["w"], "w", 0, 1) : 1f,
            };
        }

        // ---- Field helpers ------------------------------------------------------------------

        private static ProtocolException Bad(string m) => new ProtocolException(ErrorCode.BadMessage, m);
        private static ProtocolException Invalid(string m) => new ProtocolException(ErrorCode.InvalidPayload, m);

        private static void Keys(JObject o, params string[] allowed)
        {
            foreach (var p in o.Properties())
                if (Array.IndexOf(allowed, p.Name) < 0) throw Invalid($"unknown field '{p.Name}'");
        }

        private static JToken Req(JObject o, string key) => o.TryGetValue(key, out var t) ? t : throw Invalid($"missing '{key}'");

        private static string Str(JToken t, string name, int minLen, int maxLen)
        {
            if (t.Type != JTokenType.String) throw Invalid($"'{name}' must be a string");
            string s = (string)t;
            if (s.Length < minLen || s.Length > maxLen) throw Invalid($"'{name}' length out of range");
            return s;
        }

        private static string Id(JObject o, string key)
        {
            string s = Str(Req(o, key), key, 1, 64);
            if (!IdPattern.IsMatch(s)) throw Invalid($"'{key}' has invalid characters");
            return s;
        }

        private static long Int(JToken t, string name, long min, long max)
        {
            if (t.Type != JTokenType.Integer) throw Invalid($"'{name}' must be an integer");
            long v = (long)t;
            if (v < min || v > max) throw Invalid($"'{name}' out of range");
            return v;
        }

        private static double Num(JToken t, string name, double min, double max)
        {
            if (t.Type != JTokenType.Integer && t.Type != JTokenType.Float) throw Invalid($"'{name}' must be a number");
            double v = (double)t;
            if (double.IsNaN(v) || v < min || v > max) throw Invalid($"'{name}' out of range");
            return v;
        }

        private static JArray Arr(JObject o, string key, int minItems, int maxItems)
        {
            if (!(Req(o, key) is JArray a)) throw Invalid($"'{key}' must be an array");
            if (a.Count < minItems || a.Count > maxItems) throw Invalid($"'{key}' item count out of range");
            return a;
        }

        private static T Enum<T>(JObject o, string key, WireMap<T> map)
        {
            string s = Str(Req(o, key), key, 1, 64);
            if (!map.TryParse(s, out var v)) throw Invalid($"'{key}': unknown value \"{s}\"");
            return v;
        }

        // ---- Serialize ----------------------------------------------------------------------

        public static string Serialize(Envelope m)
        {
            var root = new JObject { ["v"] = Envelope.ProtocolVersion, ["id"] = m.Id, ["type"] = m.Type, ["ts"] = m.Ts };
            if (m.Corr != null) root["corr"] = m.Corr;
            root["payload"] = PayloadToJson(m.Payload);
            return root.ToString(Formatting.None);
        }

        private static JObject PayloadToJson(IPayload payload)
        {
            switch (payload)
            {
                case EmptyPayload _:
                    return new JObject();
                case HelloPayload h:
                {
                    var o = new JObject
                    {
                        ["role"] = Wire.Role.ToWire(h.Role),
                        ["protocolVersions"] = new JArray(h.ProtocolVersions.Cast<object>().ToArray()),
                        ["app"] = h.App,
                        ["platform"] = Wire.Platform.ToWire(h.Platform),
                        ["capabilities"] = new JArray(h.Capabilities.Cast<object>().ToArray()),
                    };
                    if (h.Token != null) o["token"] = h.Token;
                    return o;
                }
                case StateSetPayload s:
                {
                    var o = new JObject { ["state"] = Wire.State.ToWire(s.State) };
                    if (s.Reason != null) o["reason"] = s.Reason;
                    return o;
                }
                case StateChangedPayload c:
                    return new JObject { ["from"] = Wire.State.ToWire(c.From), ["to"] = Wire.State.ToWire(c.To), ["cause"] = Wire.Cause.ToWire(c.Cause) };
                case ExpressionSetPayload e:
                    return new JObject { ["expression"] = Wire.Expression.ToWire(e.Expression), ["intensity"] = e.Intensity, ["fadeMs"] = e.FadeMs, ["holdMs"] = e.HoldMs };
                case GazeSetPayload g:
                {
                    var o = new JObject { ["target"] = Wire.Gaze.ToWire(g.Target) };
                    if (g.Target == GazeTarget.Point) { o["x"] = g.X; o["y"] = g.Y; }
                    return o;
                }
                case SpeechBeginPayload b:
                {
                    var o = new JObject { ["utteranceId"] = b.UtteranceId };
                    if (b.DurationMs.HasValue) o["durationMs"] = b.DurationMs.Value;
                    return o;
                }
                case SpeechVisemesPayload v:
                    return new JObject
                    {
                        ["utteranceId"] = v.UtteranceId,
                        ["cues"] = new JArray(v.Cues.Select(c => (object)new JObject { ["t"] = c.T, ["v"] = Wire.Viseme.ToWire(c.V), ["w"] = c.W }).ToArray()),
                    };
                case SpeechAmplitudePayload a:
                    return new JObject { ["utteranceId"] = a.UtteranceId, ["startMs"] = a.StartMs, ["frameMs"] = a.FrameMs, ["values"] = new JArray(a.Values.Cast<object>().ToArray()) };
                case SpeechClockPayload k:
                    return new JObject { ["utteranceId"] = k.UtteranceId, ["positionMs"] = k.PositionMs };
                case SpeechEndPayload d:
                    return new JObject { ["utteranceId"] = d.UtteranceId, ["reason"] = Wire.EndReason.ToWire(d.Reason) };
                case MetricsPayload m:
                {
                    var o = new JObject { ["fps"] = m.Fps, ["frameMsP50"] = m.FrameMsP50, ["frameMsP95"] = m.FrameMsP95, ["state"] = Wire.State.ToWire(m.State) };
                    if (m.Quality.HasValue) o["quality"] = Wire.Quality.ToWire(m.Quality.Value);
                    return o;
                }
                case ErrorPayload r:
                {
                    var o = new JObject { ["code"] = Wire.Error.ToWire(r.Code), ["message"] = r.Message ?? "" };
                    if (r.RefId != null) o["refId"] = r.RefId;
                    return o;
                }
                default:
                    throw new ArgumentException("unsupported payload type " + (payload?.GetType().Name ?? "null"));
            }
        }

        /// <summary>Builds the error reply the runtime sends for a failed parse.</summary>
        public static Envelope ErrorReply(ParseResult failed, string newId, long nowMs) => new Envelope
        {
            Id = newId,
            Type = MessageType.Error,
            Ts = nowMs,
            Corr = failed.RefId,
            Payload = new ErrorPayload { Code = failed.Code, Message = Truncate(failed.Error, 512), RefId = failed.RefId },
        };

        private static string Truncate(string s, int n) => s == null ? "" : (s.Length <= n ? s : s.Substring(0, n));
    }
}
