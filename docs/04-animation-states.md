# 04 — Animation State Specifications

States are set by Ripcord with `state.set` (doc 05). The runtime's `AvatarStateMachine` (`Steven.Core/State`) applies them under the rules below and reports every change with `state.changed`.

## Summary

| State | Meaning (who is acting) | Typical Ripcord trigger | Loops? |
|---|---|---|---|
| **Idle** | Nobody. Present, at rest. | Startup; conversation finished; host lost. | Yes |
| **Listening** | User is speaking / about to. | Wake word or push-to-talk; mic capture started. | Yes |
| **Thinking** | Ripcord is working (LLM, tools, waiting on approval data). | End of user speech / request submitted. | Yes |
| **Speaking** | Steven is talking (TTS audio playing). | TTS playback starting. | Yes |
| **Attention** | A salient moment: "I noticed that." | Name called, notification, approval needed, user returns. | No — one-shot, ~1.2 s |

## Per-state specification

Default expression is applied by the runtime on entry unless the host has set one via `expression.set` (host expression wins and persists across states until replaced or its `holdMs` elapses).

### Idle
- **Body:** slow breathing loop, subtle weight shift every 8–15 s. Low amplitude; must look calm for hours.
- **Face:** `neutral` (slight relaxed smile ≤ 0.15 permitted in profile).
- **Gaze:** soft, toward user area with slow wander (±10°) and occasional saccade every 3–8 s; 15–25 % of time glancing away.
- **Blink:** every 2–6 s (random), 150 ms (60 ms close / 90 ms open), occasional double blink.
- **Mouth:** closed; `speechMix` 0.

### Listening
- **Body:** slightly more upright / leaning in (~3–5°); head tilt allowed; occasional small nod loop variant (M3 gesture layer).
- **Face:** `neutral` with mild `browInnerUp`/`eyeWide` engagement (≤ 0.2, via profile "listening" bias).
- **Gaze:** locked on user (`user`), micro-saccades only; no wander.
- **Blink:** slightly less frequent (3–7 s).
- **Mouth:** closed.

### Thinking
- **Body:** reduced motion, small posture change (e.g. weight back, hand-to-chin variant later).
- **Face:** `focused` (light brow lowering, slight lip press).
- **Gaze:** averted up-aside (`aside`) for 1–3 s at a time, returning to user briefly — gaze aversion signals cognitive effort.
- **Blink:** normal-to-increased (2–4 s).
- **Mouth:** closed. Must remain readable for long waits (≥ 30 s) without repetition being obvious: clip set ≥ 2 variants (M2 requires 1).

### Speaking
- **Body:** speaking loop with light head motion (beat-like nods, ±3°), shoulders mostly still. Gesture layer in M3.
- **Face:** host expression or `neutral`; mouth region driven by lip-sync (`speechMix` → ~0.9 within 80 ms of audio start, → 0 within 120 ms of `speech.end`).
- **Gaze:** on user ~70 %; short aversions (0.3–0.8 s) at phrase starts.
- **Blink:** every 3–5 s.
- **Lip-sync timing source:** `speech.clock` playback position (doc 05 §Lip-sync). If no viseme cues have arrived, amplitude drives `jawOpen` (+ small `mouthFunnel`) as fallback. If neither, mouth stays at rest — **no fake mouth flapping.**
- Barge-in: `Speaking → Listening` is allowed instantly; the host sends `speech.end{reason: interrupted}`.

### Attention (transient)
- **Body:** one-shot clip: small head lift/turn toward target, slight shoulder rise. Duration **1200 ms** (`AttentionDurationMs`).
- **Face:** brief `surprised` at 0.3–0.4 intensity, decaying to the underlying expression.
- **Gaze:** snaps to user (or to `point` target if set) within 100 ms, head follows over 200 ms.
- **Blink:** one blink at onset.
- **Exit:** see rules.

## Transition rules (implemented and tested)

1. Any of Idle/Listening/Thinking/Speaking may go to any other state on command. Requesting the current state is a no-op (no `state.changed`).
2. Entering **Attention** remembers the interrupted state.
3. With no further command, Attention returns to the interrupted state after **1200 ms** (`cause: attention_complete`).
4. A command received during Attention is held until **400 ms** (`AttentionMinDwellMs`) have elapsed since Attention began, then applied (`cause: command`). The latest such command wins.
5. Attention requested during Attention restarts the timer and keeps the original return state.
6. Host lost (doc 05 §Heartbeat) → **Idle** immediately (`cause: host_lost`); any held command is discarded.

Tests: `tools/core-tests/Steven.Core.Tests/StateMachineTests.cs`.

## Body blend times (Animator crossfade, fixed time)

| To → | Idle | Listening | Thinking | Speaking | Attention |
|---|---|---|---|---|---|
| Crossfade | 0.40 s | 0.25 s | 0.30 s | 0.15 s | 0.10 s |

Rationale: entering Speaking and Attention must be fast to feel responsive; settling to Idle is slow to feel calm.

## Animator controller structure (`AC_<Name>`)

- **Base layer:** five states named exactly `Idle`, `Listening`, `Thinking`, `Speaking`, `Attention`. **No Animator transitions**; the `AnimatorDriver` calls `CrossFadeInFixedTime(stateName, blend)` on each `StateChange`. This keeps the logic in tested code and the controller trivial.
- Variant clips inside a state: a sub-state machine or blend tree selected by an integer parameter `Variant`, randomised by the driver on loop boundaries.
- **Additive layer (M3):** gestures (nods, hand beats).
- Face, eyes and jaw are **not** in the Animator (doc 03 §Face layering).
