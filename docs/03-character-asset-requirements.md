# 03 — Character Asset Requirements

Applies to Steven and to any placeholder or future character. Style target: **stylized-realistic** — realistic proportions and lighting response, simplified surface detail (no pore-level texture, slightly enlarged eyes, clean silhouette). This style is chosen partly because it is cheaper and avoids the uncanny-valley risk of photoreal faces on mobile.

Framing assumption: head and upper torso, seated or standing, camera ~0.8–1.5 m. Full-body locomotion is out of scope.

## 1. Delivery format

| Item | Requirement |
|---|---|
| File | FBX (binary, 2020 format). One file for mesh + skeleton; animation clips as separate FBX files on the same skeleton. |
| Units / axes | Metres, scale factor 1, Y-up on import into Unity, character faces +Z. |
| Pose | Bind pose = T-pose or A-pose, consistent across all files. |
| Meshes | Separate meshes: `Head` (face, carries **all** blendshapes), `Body`, `Eyes` (L/R), `Teeth`, `Tongue`, `Hair`, `Clothing`. Only `Head` (and `Teeth`/`Tongue` where needed for mouth shapes) may contain blendshapes. |
| Two variants | `SK_<Name>` (desktop) and `SK_<Name>_Mobile` with the same skeleton and blendshape names, reduced geometry/textures. |

## 2. Skeleton

- Must map cleanly to **Unity Humanoid** with no missing required bones: Hips, Spine, Chest, UpperChest (recommended), Neck, Head, shoulders, arms, hands (fingers optional but recommended for gestures), legs, feet.
- Required face bones: `Jaw`, `Eye_L`, `Eye_R`. Eye bones are used for gaze (rotation); `eyeLook*` blendshapes, if present, are used only for lid/skin follow.
- ≤ 90 bones total desktop, ≤ 75 mobile (finger bones may be dropped on mobile).
- Skin weights: ≤ 4 influences per vertex. Mobile Low tier will run with 2 (Unity quality setting) — weights must still look acceptable at 2.

## 3. Facial blendshapes (the face interface)

**Required:** the 52 ARKit blendshapes, named **exactly** as in `Steven.Core.Face.ArkitBlendshape` (camelCase, e.g. `jawOpen`, `mouthSmileLeft`, `eyeBlinkRight`). Names are matched case-sensitively at load; missing channels are logged and ignored, never fatal.

- Weight range authored so that 1.0 = full ARKit-equivalent extent; no shape should need >1.0 to read.
- Symmetry: Left/Right are the **character's** left/right (ARKit convention).
- Blendshape normals: authored or calculated; must not shade-break around the mouth at 1.0.
- Combination quality: `jawOpen` + `mouthClose` (lip seal with open jaw) and `jawOpen` + `mouthFunnel/Pucker` must not intersect teeth. Corrective shapes are allowed, named `corr_<a>_<b>`, and are driven by the runtime only if listed in the character profile.

**Not required on the mesh:** dedicated viseme or expression shapes. Visemes and expressions are **data**:

- `VisemeProfile` — for each of the 15 visemes (`sil pp ff th dd kk ch ss nn rr aa e ih oh ou`), a pose over the 52 channels.
- `ExpressionProfile` — for each expression (`neutral happy amused concerned curious focused surprised apologetic`), a pose over the 52 channels at intensity 1.0. Intensity scales the pose linearly.

Both profiles are per-character assets, tuned in-engine (Milestone 2).

## Face layering

Implemented by `FaceMixer` (`Steven.Core`), evaluated once per frame:

1. **Expression** — base value for every channel (current expression pose, crossfading over `fadeMs`).
2. **Speech** — on mouth-region channels only (`jaw*`, `mouth*`, `cheekPuff`, `tongueOut`), output crossfades from the expression value toward the current viseme pose by `speechMix` (0 when silent, ramps to ~0.85–1.0 while speaking). Brows, eyes, cheeks-squint and nose keep the expression, so a smile still reads in the eyes while talking.
3. **Blink** — `eyeBlinkLeft/Right = max(current, blink)`, so blinks always complete regardless of expression.
4. Clamp to [0,1]. The engine sink multiplies by 100 for Unity's blendshape range.

Gaze (eye/head bones) is applied separately by the gaze controller, after the Animator, so it overrides animation on those bones.

## 4. Budgets

| | Desktop (`SK_<Name>`) | Mobile (`SK_<Name>_Mobile`) |
|---|---|---|
| Triangles, all meshes | ≤ 60k | ≤ 25k |
| Head mesh vertices (blendshape carrier) | ≤ 12k | ≤ 6k |
| Materials / draw calls | ≤ 4 materials (skin, eyes, hair, clothing) | ≤ 4, prefer 3 (merge eyes into skin atlas) |
| Head textures | 2048² | 1024², ASTC 6×6 |
| Body/clothing textures | 2048² | 1024² |
| Hair | Alpha-tested cards (alpha clip), ≤ 15k tris desktop | Alpha-tested cards, ≤ 5k tris; no alpha-blended hair |
| Blendshapes | 52 ARKit + ≤ 10 correctives | Same names; correctives optional |

## 5. Materials and shading

- Start on **URP Lit** (metallic workflow): BaseMap, NormalMap, MaskMap (metallic/AO/smoothness packed).
- Skin and eyes will move to a Shader Graph with a cheap scattering approximation (wrap lighting / pre-integrated lookup) in a later milestone. **No screen-space subsurface scattering, no HDRP-only features.**
- Eyes: separate cornea not required; a single eye mesh with baked iris depth/parallax is acceptable on mobile.

## 6. Animation clips

- Humanoid, same skeleton as the mesh, 30 fps source, root motion **off** (character is stationary).
- Naming: `A_<Name>_<State>_<Description>_<NN>` e.g. `A_Steven_Idle_Breath_01`.
- Loops must be seamless (first frame == last frame; Unity "Loop Time" + "Loop Pose").
- Body clips **must not animate the jaw or face blendshapes** — the face is owned by code.
- Minimum clip set for Milestone 2: one loop per state for Idle, Listening, Thinking, Speaking, plus one one-shot for Attention (see doc 04).

## 7. Naming summary

| Asset | Pattern |
|---|---|
| Skinned mesh | `SK_<Name>`, `SK_<Name>_Mobile` |
| Material | `M_<Name>_<Part>` |
| Texture | `T_<Name>_<Part>_<Map>` (Map ∈ BaseMap, Normal, Mask) |
| Clip | `A_<Name>_<State>_<Desc>_<NN>` |
| Animator controller | `AC_<Name>` |
| Profiles | `ExpressionProfile_<Name>`, `VisemeProfile_<Name>` |

## 8. Acceptance checklist (per character delivery)

- [ ] Imports as Humanoid with a green avatar configuration, no bone remap edits needed.
- [ ] All 52 ARKit names present on `Head` (runtime log shows 0 missing).
- [ ] Each of the 15 visemes and 8 expressions can be posed from the 52 channels without intersections.
- [ ] Budgets in §4 met for both variants.
- [ ] Licence permits modification and redistribution inside Ripcord apps (required for any placeholder too).
