# 06 — Milestone 1 Implementation Plan and Status

**Milestone 1 goal:** a technical foundation that later milestones build on without redesign — settled architecture, a verified communication contract, verified engine-free core logic, and a Unity 6 URP project that responds to that contract on Windows and Android with a placeholder character.

Status key: ✅ done and verified · 🟡 done, verification pending · ⛔ blocked · ⬜ not started

## Work items

| # | Item | Status | Evidence / blocker |
|---|---|---|---|
| 1.1 | Environment assessment | ✅ | `docs/00`. Limited: Windows machine not attached; Ripcord GitHub repo is README-only. |
| 1.2 | Architecture and settled decisions | ✅ | `docs/01` (A1–A10). |
| 1.3 | Directory structure | ✅ | `docs/02`; created in repo. |
| 1.4 | Character asset requirements | ✅ | `docs/03`. |
| 1.5 | Animation state specifications | ✅ | `docs/04`. |
| 1.6 | Runtime protocol: spec + JSON Schema + examples | ✅ | `docs/05`, `protocol/`. `python3 protocol/tests/test_examples.py` → 3/3 pass (15 valid accepted, 10 invalid rejected). |
| 1.7 | `Steven.Core`: state machine, face interface/mixer, protocol codec | ✅ (outside Unity) / 🟡 (inside Unity) | Compiles as netstandard2.1 / C# 9 with warnings-as-errors; `dotnet test` → 49/49 pass, including codec ⇄ shared examples. **Not yet compiled by the Unity Editor.** |
| 1.8 | Create Unity 6 URP project around `Assets/Steven`, add Newtonsoft package | ⛔ | Needs Unity Hub/Editor on the Windows machine. Steps: `unity/README.md`. |
| 1.9 | Unity layer: `WebSocketTransport`, `Dispatcher` (handshake, heartbeat, host-lost), `AnimatorDriver`, `SkinnedMeshBlendshapeSink`, `MetricsReporter` | ⬜ | Deliberately not written blind: must be compiled and run in the Editor. Depends on 1.8. |
| 1.10 | Dev host sender: a small script that replays `protocol/examples` sequences to the runtime over WebSocket | ⬜ | Will use whatever WebSocket library the Ripcord backend already uses (unknown, see 00) to avoid adding a dependency. |
| 1.11 | Placeholder character meeting `docs/03` (ARKit 52, Humanoid, licence OK) + minimal clips (4 loops + Attention one-shot, can be very simple) | ⬜ | Owner to choose source (e.g. Character Creator export, a licensed ARKit-ready model, or a Blender-made test head). |
| 1.12 | Windows standalone build: placeholder reacts to `state.set` / `expression.set`; `metrics` reported | ⬜ | Depends on 1.8–1.11. |
| 1.13 | Android build (empty scene + placeholder) on target device: measure fps / frame time / thermals for 30 min | ⬜ | Depends on 1.8, 1.11 and a named device. Standalone APK first — **no Ripcord Android changes in M1.** |

## Milestone 1 exit criteria

1. ✅ Contract and core logic verified by automated tests (items 1.6, 1.7).
2. ⬜ `Steven.Core` compiles inside Unity 6 with zero warnings.
3. ⬜ On Windows, a Python sender drives the placeholder through all five states and three expressions over `ws://127.0.0.1`; every `state.set` yields a correct `state.changed`; invalid examples yield `error` and have no visible effect.
4. ⬜ Android standalone build sustains ≥ 30 fps for 30 min on the target device with the mobile placeholder; numbers recorded in `docs/perf/`.

**Milestone 1 is therefore partially complete:** all specification deliverables and the verifiable engine-free foundation are done; the Unity-Editor half (1.8–1.13) is not started because it requires the Windows machine.

## Order of work for the remaining items (on the Windows machine)

1. 1.8 → open project, confirm `Steven.Core` compiles (exit criterion 2).
2. 1.9 transport + dispatcher, with Unity EditMode tests re-using `protocol/examples`.
3. 1.10 sender. 1.11 placeholder in parallel.
4. 1.9 presentation pieces (AnimatorDriver, blendshape sink) against the placeholder.
5. 1.12, then 1.13.

## Later milestones (outline only — not to be redesigned now)

- **M2 — Live link:** Steven Bridge in the PC backend (after inspecting it): token issuance, Ripcord pipeline → `state.set`, ElevenLabs with-timestamps → `speech.visemes`, playback clock. Lip-sync layer, expression/viseme profiles tuned.
- **M3 — Presence:** gaze controller, procedural blink tuning, gesture layer, Thinking/Idle variants; final Steven character art.
- **M4 — Android integration:** Unity as a Library inside `AIAssistantApp` (Compose `AndroidView` host + relay). Each Ripcord file change justified in the PR.
- **M5 — Polish/perf:** skin/eye Shader Graph, quality tiers tuned per device.

## Open decisions for the owner

1. Backend OS: Windows 11 (directive) or Linux (Ripcord README)? Affects only where the Bridge runs.
2. ElevenLabs (cloud) vs. the fully-local goal in the Ripcord README: accept cloud TTS, or plan a local TTS? Steven supports either.
3. Placeholder character source (1.11) and target Android device (1.13).
