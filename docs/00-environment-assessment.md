# 00 — Environment Assessment

Assessed 2026-12-19 from a cloud development session. **No Windows machine was attached to the session**, so nothing on the Windows 11 PC (including the `AIAssistantApp` Android project) could be inspected directly. The findings below are limited to what was actually reachable.

## What was inspected

| Source | Finding |
|---|---|
| `emoKD/tHree` (this repo) | Empty. No commits. Used as the home of the Steven project. |
| Ripcord GitHub repository (private) | A single README file. **No source code.** Read-only; nothing was modified. |
| Ripcord README | A short project overview (summarised in the discrepancies below; private, not reproduced here). |
| Other repositories visible to the session | Not opened: nothing indicates they are Ripcord, and the directive names Ripcord only. |
| Local Android project `AIAssistantApp` | **Not reachable.** Kotlin/Compose structure, Gradle/AGP versions, minSdk, existing audio/TTS/network code are unknown. |
| PC backend (Python) | **Not reachable.** Framework (FastAPI, aiohttp, Flask…), existing WebSocket support, how ElevenLabs is called, and how audio reaches the phone are unknown. |

## Discrepancies that need an owner decision

1. **Backend host OS.** The directive says the backend is Windows 11 + Python + LM Studio. The Ripcord README describes the model host as a Linux server. Steven's design does not depend on which is true (the runtime only talks the protocol in `docs/05`), but the Steven Bridge's install location and the Windows runtime's connection target do.
2. **Privacy statement vs. ElevenLabs.** The Ripcord README describes the system as fully local. ElevenLabs is a cloud TTS service: every spoken reply's text is sent to it. The protocol is deliberately TTS-provider-agnostic (it carries only timing data: visemes, amplitude, playback clock), so a local TTS can replace ElevenLabs later without touching Steven. The README or the provider choice should be reconciled; Steven does not decide this.

## Consequences for Milestone 1

- Steven is built **against a protocol, not against Ripcord internals.** Nothing in Steven imports or assumes Ripcord code.
- **No Ripcord file was modified.** Integration points (a "Steven Bridge" in the backend, a Unity-as-a-Library host view in the Android app) are specified in `docs/01` and scheduled for later milestones, after their code has been inspected.
- Unity Editor work (creating the URP project, building to Windows/Android, device profiling) requires the Windows machine and is listed as remaining work in `docs/06`.

## Tooling available in this session (and what it was used for)

| Tool | Use |
|---|---|
| Python 3.13 + `jsonschema` 4.26 | Validates protocol examples against the JSON Schema (dev-only). |
| .NET SDK 8.0.134 (installed in the session container only) | Compiles the engine-free `Steven.Core` sources as **netstandard2.1 / C# 9** (Unity 6's constraints) and runs 49 unit tests. Not a dependency of Steven or Ripcord. |
| Unity Editor | **Not available** (Linux cloud container, no license/Hub). |

## Information still needed from the Windows machine

To be collected at the start of Milestone 2 (or by attaching the machine to a session):

- `AIAssistantApp`: `settings.gradle(.kts)`, app `build.gradle(.kts)` (AGP, Kotlin, compileSdk/minSdk/targetSdk, ABI filters), the screen where Steven will appear, and how TTS audio is currently received and played.
- Backend: entry point, web framework and any existing WebSocket endpoint, the ElevenLabs call site (endpoint used; whether `with-timestamps` is used), Tailscale address/port conventions.
- Target hardware: Windows GPU model; Android device model(s).
