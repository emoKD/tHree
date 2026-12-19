# Steven — visual runtime for Ripcord

Steven is the persistent 3D digital-human interface for Ripcord (Windows 11 and Android), built on **Unity 6 + URP**.
Ripcord is the brain; Steven is the face: it renders and animates, and talks to Ripcord only through a versioned JSON protocol.
It never holds ElevenLabs or other provider credentials.

## Milestone 1 status

Specification and engine-free foundation: **done and tested**. Unity Editor work: **not started** (needs the Windows machine).
Details: [`docs/06-milestone-1-plan.md`](docs/06-milestone-1-plan.md).

| Doc | Contents |
|---|---|
| [00](docs/00-environment-assessment.md) | Environment assessment, discrepancies, what could not be inspected |
| [01](docs/01-architecture.md) | Architecture, settled decisions, security, performance design |
| [02](docs/02-directory-structure.md) | Directory structure |
| [03](docs/03-character-asset-requirements.md) | Character asset requirements, face layering, budgets |
| [04](docs/04-animation-states.md) | Idle / Listening / Thinking / Speaking / Attention specifications |
| [05](docs/05-runtime-protocol.md) | Runtime communication contract (protocol v1) |
| [06](docs/06-milestone-1-plan.md) | Milestone 1 plan, status, exit criteria |

## Checks

```
python3 protocol/tests/test_examples.py          # schema ⇄ examples (needs: pip install jsonschema)
dotnet test tools/core-tests/Steven.Core.Tests   # Steven.Core under Unity's C# 9 / netstandard2.1 limits
```

Unity project setup: [`unity/README.md`](unity/README.md).
