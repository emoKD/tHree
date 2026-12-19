# Steven Runtime — Unity project setup (Windows)

The repository holds only Steven's own code under `StevenRuntime/Assets/Steven`. Unity-generated files (`Packages/`, `ProjectSettings/`, URP assets) are created by Unity itself so that their versions match the installed Editor exactly — they are not hand-written.

## One-time setup

1. Install **Unity Hub** and the current **Unity 6 LTS** Editor with modules: *Windows Build Support (IL2CPP)*, *Android Build Support* (+ OpenJDK, Android SDK & NDK).
2. In Unity Hub: **New project → Universal 3D** template, name `StevenRuntime`, location: any empty temporary folder.
3. Close Unity. Copy the generated `Assets/`, `Packages/`, `ProjectSettings/` from the temporary project **into** `tHree/unity/StevenRuntime/` (merge — do not overwrite `Assets/Steven`). Delete the template's sample scene/readme assets if unwanted.
4. Open `tHree/unity/StevenRuntime` in Unity Hub (*Add → Add project from disk*).
5. **Window → Package Manager → + → Add package by name:** `com.unity.nuget.newtonsoft-json` (Unity's official Newtonsoft package; required by `Steven.Core`).
6. Confirm the Console shows **no errors and no warnings** from `Steven.Core` (Milestone 1 exit criterion 2).
7. Commit `Packages/manifest.json`, `Packages/packages-lock.json`, `ProjectSettings/`, and the `.meta` files Unity generated for `Assets/Steven`.

## Player settings to set at that point

| Setting | Windows | Android |
|---|---|---|
| Scripting backend | IL2CPP | IL2CPP |
| API compatibility | .NET Standard 2.1 | .NET Standard 2.1 |
| Graphics APIs | Direct3D11 | Vulkan, OpenGLES3 |
| Target architectures | x86_64 | ARM64 only |
| Color space | Linear | Linear |

## Checking Core without Unity

```
dotnet test tools/core-tests/Steven.Core.Tests
```
compiles the same `Assets/Steven/Runtime/Core` sources under netstandard2.1 / C# 9.
