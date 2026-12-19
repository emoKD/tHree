# 01 — Project Architecture

## Principle

**Ripcord is the brain; Steven is the face.** Steven renders, animates and reports. It does not run models, call TTS, hold provider credentials, or decide what to say. Ripcord tells it *what state it is in* and *when audio is playing*; Steven decides *how that looks*.

## System view

```
┌──────────────── PC backend (Python, Windows 11 per directive) ────────────────┐
│  Ripcord core ── LM Studio (OpenAI-compatible, local)                          │
│      │                                                                         │
│      ├── TTS: ElevenLabs  ◄── API key lives ONLY here                          │
│      │     returns audio + character timing (with-timestamps endpoint)         │
│      │                                                                         │
│      └── Steven Bridge (new module, Milestone 2)                               │
│            • maps Ripcord pipeline events → Steven protocol messages           │
│            • converts TTS timing → viseme cues / amplitude envelope            │
│            • WebSocket server, 127.0.0.1 by default                            │
└───────────────┬─────────────────────────────────────────┬─────────────────────┘
                │ WebSocket, JSON text frames              │ existing Ripcord channel
                │ (localhost; Tailscale only if remote)    │ over Tailscale (unchanged)
                ▼                                          ▼
   ┌─────────────────────────┐            ┌─────────────────────────────────────┐
   │ Steven.exe (Windows)    │            │ Ripcord Android app (Kotlin/Compose)│
   │ Unity 6 URP standalone  │            │  ├─ plays TTS audio (as today)      │
   └─────────────────────────┘            │  ├─ relays Steven messages + speech │
                                          │  │   clock to Unity in-process      │
                                          │  └─ AndroidView ← Unity as a Library│
                                          │       (same Steven runtime build)   │
                                          └─────────────────────────────────────┘
```

## Settled decisions

| # | Decision | Reason |
|---|---|---|
| A1 | **Unity 6 LTS + URP**, one project for Windows and Android. | Directive. URP is the only Unity pipeline that targets both with one content set. |
| A2 | **Separate repo/project** (`tHree`). Ripcord code is not copied, forked or wrapped. | Requirement 2/3. Coupling is only the protocol. |
| A3 | **Ripcord sends explicit states** (`state.set`); Steven does not infer them from conversation events. | Ripcord already knows its pipeline stage; one source of truth; deterministic behaviour. Steven only enforces presentation rules (Attention timing, blends). |
| A4 | **One JSON protocol, two transports.** Windows: WebSocket to the Bridge. Android: in-process string bridge from the Ripcord app. | The runtime code above `ITransport` is identical on both platforms. Android Unity never opens a network socket, so it needs no token and no Tailscale awareness. |
| A5 | **Audio is not carried by the Steven protocol.** Whichever device plays audio today keeps doing so and reports its playback position (`speech.clock`). | Does not alter existing Ripcord audio behaviour. Lip-sync locks to the real playback clock, which is the only clock that matters. |
| A6 | **Lip-sync data is computed on the backend** from TTS timing (viseme cues), with an amplitude envelope as fallback. | The runtime never touches ElevenLabs. Provider-agnostic: a local TTS that yields timing or PCM slots in. |
| A7 | **Face = 52 ARKit blendshapes** as the canonical channel set; visemes and expressions are data (poses over those 52 channels). | Industry-standard rig target (Character Creator, Blender add-ons, ARKit capture). Keeps the mesh contract small and the protocol mesh-independent. |
| A8 | **Body via Unity Humanoid (Mecanim) Animator; face driven by code**, not the Animator. | Humanoid allows retargeting purchased/captured clips. Code-driven face gives deterministic layering (`FaceMixer`) and is cheaper than many Animator face layers. |
| A9 | **Engine-free core assembly** (`Steven.Core`, `noEngineReferences: true`) for state, face mixing and protocol. | Unit-testable outside Unity; no `UnityEngine` dependency in logic. |
| A10 | **JSON via Unity's official Newtonsoft package** (`com.unity.nuget.newtonsoft-json`). | `JsonUtility` cannot express the protocol (optional fields, polymorphic payloads). This is the only third-party code dependency. |

## Steven runtime layers

```
ITransport  (WebSocketTransport | AndroidBridgeTransport)        Unity layer   [M2]
   │ string frames
ProtocolCodec  — strict parse/serialize, error replies            Steven.Core   [done]
   │ Envelope
Dispatcher  — routes messages, heartbeat, host-lost detection     Unity layer   [M2]
   │
AvatarStateMachine — 5 states, Attention rules                    Steven.Core   [done]
   │ StateChange
Presentation
   ├─ AnimatorDriver — body crossfades per state                  Unity layer   [M2]
   ├─ GazeController — eye/head bones, per-state gaze behaviour   Unity layer   [M3]
   └─ FaceController
        ├─ ExpressionLayer (profile, fades, holds)                 [M2]
        ├─ LipSyncLayer (cue track + playback clock)               [M2]
        ├─ BlinkLayer (procedural)                                 [M2]
        └─ FaceMixer → IBlendshapeSink                             Steven.Core [done] / sink [M2]
                         └─ SkinnedMeshBlendshapeSink (name→index map, ×100)
MetricsReporter — fps / frame-time percentiles → `metrics`        Unity layer   [M2]
```

## Security

- ElevenLabs keys and any other permanent provider credentials exist **only on the PC backend**. The runtime has no code path that accepts one; the protocol's strict envelope rejects unknown fields (see example `invalid/extra-envelope-field.json`).
- The only credential the runtime ever sees is a **short-lived session token** in `hello`, issued by the Bridge, desktop WebSocket path only.
- Bridge listens on **127.0.0.1** by default. Exposing it on the Tailscale interface is opt-in, still token-gated; never on a LAN/public interface.
- Android path has no network surface in Unity at all.

## Performance design

| | Windows | Android |
|---|---|---|
| Target | 60 fps @ 1080p, mid-range discrete GPU (GTX 1660 / RX 6600 class) | 30 fps sustained for 30 min without thermal throttling on a Snapdragon 8 Gen 1-class device; 60 fps on flagships via quality tier |
| Graphics API | DX11 (DX12 optional later) | Vulkan, GLES 3.2 fallback |
| Rendering | Forward+, MSAA 4×, soft shadows (1 directional) | Forward, MSAA 2×, no real-time shadows on Low (baked/blob contact shadow) |
| Post | Tonemapping, light bloom | Tonemapping only on Low/Medium |
| Character | LOD0 (see doc 03 budgets) | LOD0-mobile asset variant, ASTC textures |
| Runtime | Unity `Application.targetFrameRate`; render only when visible | Render only while the Steven view is visible; pause Unity when the view is hidden (UaaL `pause`) |

Quality tiers (Low/Medium/High) are reported in `metrics` so the host can see what the device is running.

Rules that matter most for cost, all enforced by the asset spec: blendshapes live on a **separate head mesh** (few vertices carry deltas), **alpha-tested** hair cards (no sorted transparency), **≤ 4 materials**, one real-time light.

## Android integration approach (Milestone 4, requires inspecting AIAssistantApp first)

Unity as a Library: Unity exports a `unityLibrary` Gradle module that the Ripcord app includes; a Compose `AndroidView` hosts the Unity player view. Ripcord app changes are therefore limited to: Gradle include, one host composable, and a small relay that forwards Steven messages and the speech clock. Known constraints to plan around: one Unity instance per process, APK size grows by tens of MB, and Unity's minSdk/ABI (arm64-v8a) must be compatible with the app's. These changes will be justified and reviewed before being made.
