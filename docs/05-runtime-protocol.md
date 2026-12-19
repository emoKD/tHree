# 05 — Runtime Communication Contract (Steven Protocol v1)

Machine-readable definition: `protocol/schema/steven-protocol.v1.schema.json` (JSON Schema 2020-12). This document is the normative behaviour; the schema is the normative shape. Where they disagree, fix one — `protocol/tests` and `tools/core-tests` check both against the same examples.

## 1. Roles and transports

- **Host** — Ripcord (the PC backend's Steven Bridge on Windows; the Ripcord Android app on Android).
- **Runtime** — the Steven Unity player.

| Platform | Transport | Framing | Auth |
|---|---|---|---|
| Windows | WebSocket; runtime is the **client**, Bridge is the server at `ws://127.0.0.1:<port>/steven` (port configured on the backend; Tailscale interface opt-in) | One message per text frame, UTF-8 | `hello.token` (short-lived, issued by the backend) |
| Android | In-process: app → Unity via `UnityPlayer.UnitySendMessage(gameObject, "OnHostMessage", json)`; Unity → app via an `AndroidJavaProxy` callback | One message per call | None (same process) |

The JSON is identical on both. Max message size: 256 KiB. The codec rejects anything else listed in §6.

## 2. Envelope

```json
{ "v": 1, "id": "h-3", "type": "state.set", "ts": 1766160001000, "corr": "optional", "payload": { } }
```

| Field | Rule |
|---|---|
| `v` | Protocol major version. Always `1` here. |
| `id` | Sender-unique, 1–64 chars `[A-Za-z0-9._:-]`. Recommended: `<h|r>-<counter>`. |
| `type` | One of the message types below. |
| `ts` | Sender wall-clock, epoch ms. **Diagnostic only** — never used for timing. |
| `corr` | `id` of the message being answered (`pong`, `error`, `state.changed`, `hello` reply). |
| `payload` | Object, shape determined by `type`. Unknown fields are rejected. |

No other envelope fields are allowed. In particular, no credentials of any kind other than `hello.token`.

## 3. Messages

### Host → Runtime

| type | payload | Effect |
|---|---|---|
| `hello` | `role:"host"`, `protocolVersions:[1]`, `app`, `platform`, `capabilities?`, `token?` | Opens the session. Must be first. |
| `ping` | `{}` | Runtime replies `pong` with `corr`. |
| `state.set` | `state` ∈ idle·listening·thinking·speaking·attention, `reason?` (≤128, logging only) | Request state (doc 04 rules). |
| `expression.set` | `expression` ∈ neutral·happy·amused·concerned·curious·focused·surprised·apologetic, `intensity?` 0–1 (1), `fadeMs?` 0–5000 (250), `holdMs?` 0–60000 (0 = until replaced) | Sets the expression layer. |
| `gaze.set` | `target` ∈ user·idle·aside·down·point; `x`,`y` ∈ [-1,1] required for `point` (screen-relative, +x right, +y up) | Overrides the state's default gaze until the next state change or `gaze.set{target:"idle"}`. |
| `speech.begin` | `utteranceId`, `durationMs?` | Opens an utterance timeline. |
| `speech.visemes` | `utteranceId`, `cues:[{t, v, w?}]` (1–2000) | Appends viseme cues; `t` = ms from utterance audio start. May arrive in several chunks (streaming TTS). Runtime sorts by `t` on insert. |
| `speech.amplitude` | `utteranceId`, `startMs`, `frameMs` 5–100, `values[]` 0–1 | Fallback mouth driver; appended like cues. |
| `speech.clock` | `utteranceId`, `positionMs` | Audio playback position **as measured by the device playing it**. Send at ≥ 10 Hz while playing, and immediately on start/seek. |
| `speech.end` | `utteranceId`, `reason` ∈ completed·interrupted·failed | Closes the utterance; mouth returns to rest within 120 ms. |

### Runtime → Host

| type | payload | When |
|---|---|---|
| `hello` | `role:"runtime"`, versions, `app`, `platform`, `capabilities` | Reply to host `hello` (`corr` = host hello id). |
| `pong` | `{}` | Reply to `ping`. |
| `state.changed` | `from`, `to`, `cause` ∈ command·attention_complete·host_lost | Every applied state change. `corr` = the `state.set` id when cause is `command`. |
| `metrics` | `fps`, `frameMsP50`, `frameMsP95`, `state`, `quality?` | Every 5 s if host declared the `metrics` capability. |
| `error` | `code`, `message` (≤512), `refId?` | Any rejected message. Runtime never closes the connection for a bad message. |

Viseme ids: `sil pp ff th dd kk ch ss nn rr aa e ih oh ou` (Oculus/OVR set).

## 4. Session lifecycle

1. Transport opens. Host sends `hello`. Runtime picks the highest common version; if none → `error{code:"unsupported_version"}` and the runtime closes the transport.
2. Desktop: missing/invalid `token` → `error{code:"unauthorized"}`, close. (Token validation is the Bridge's issuance plus the runtime's comparison against the token it was launched with, e.g. a command-line argument or a file written by the backend; mechanism finalised in M2 once the backend is inspected.)
3. Runtime replies `hello`. Every session starts in **Idle** (a new session follows either startup or host loss, both of which leave the runtime Idle), so the host knows the state without a sync message.
4. Messages other than `hello` before the handshake → `error{code:"bad_message"}`, ignored.

## 5. Heartbeat and host loss

- Host sends `ping` every 5 s when it has nothing else to send.
- If the runtime receives **nothing for 15 s**, or the transport closes, it treats the host as lost: state → Idle (`cause: host_lost`), active utterance ended, expression → neutral. Desktop runtime reconnects with backoff 1 s → 2 s → 5 s → 10 s (cap).

## 6. Errors

| code | Meaning |
|---|---|
| `bad_message` | Not JSON, not an object, envelope field missing/invalid/unknown, or pre-handshake message. |
| `unsupported_version` | `v` ≠ a supported version. |
| `unknown_type` | `type` not defined in this version. Forward-compatibility: newer hosts must check runtime capabilities/version before sending new types. |
| `invalid_payload` | Payload field missing, wrong type, out of range, unknown enum value, or unknown field. |
| `unauthorized` | Bad/missing token (desktop). |
| `internal` | Runtime bug; message ignored. |

Rejected messages have **no effect**. Implemented by `ProtocolCodec.Parse` / `ProtocolCodec.ErrorReply`.

## 7. Lip-sync timing model

- The utterance timeline is driven by `speech.clock.positionMs`. Between clocks the runtime extrapolates with its own monotonic clock. On a new clock: if |error| > 80 ms snap; otherwise slew to it over 100 ms.
- Before the first clock arrives the runtime holds the mouth at rest (it does **not** guess a start time). Hosts should send a clock with `positionMs: 0` when playback actually starts.
- Cue evaluation (M2): current viseme = last cue with `t ≤ position`, crossfaded with the next over a 60–80 ms coarticulation window.
- Producing cues (Bridge, M2): ElevenLabs' *with-timestamps* TTS responses provide per-character start/end times; the Bridge maps characters → visemes (grapheme rules first; phoneme-based later if needed) and sends `speech.visemes`. If timing is unavailable, the Bridge computes an RMS envelope from the PCM it already has and sends `speech.amplitude`.

## 8. Ordering and delivery

- Messages are processed in arrival order. Both transports are ordered and reliable.
- Late cues for an ended or unknown `utteranceId` are dropped silently.
- A new `speech.begin` while another utterance is active implicitly ends the old one (`interrupted`).

## 9. Typical sequence

```
host    → hello                         runtime → hello            (session starts in idle)
host    → state.set listening           runtime → state.changed idle→listening
host    → state.set thinking            runtime → state.changed listening→thinking
host    → expression.set focused
host    → speech.begin u-42
host    → speech.visemes u-42 [...]     (may repeat while TTS streams)
host    → state.set speaking            runtime → state.changed thinking→speaking
host    → speech.clock u-42 0 … 480 …   (≥10 Hz, from the audio player)
host    → speech.end u-42 completed
host    → state.set idle                runtime → state.changed speaking→idle
```

Example messages for every type: `protocol/examples/valid/`.

## 10. Versioning

- Additive, optional fields or new message types → still `v: 1` only if gated by a new `capabilities` entry the peer advertised. Otherwise bump `v`.
- Removing or changing meaning of anything → `v: 2`. Runtimes may support several versions, advertised in `hello.protocolVersions`.
