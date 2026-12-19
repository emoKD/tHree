"""Validates protocol/examples against the v1 JSON Schema.

Run from the repo root:  python -m pytest protocol/tests   (or: python protocol/tests/test_examples.py)
Dev-only dependency: jsonschema >= 4.18 (not needed by Steven or Ripcord at runtime).
"""
import json
import pathlib
import sys

from jsonschema import Draft202012Validator

ROOT = pathlib.Path(__file__).resolve().parents[1]
SCHEMA = json.loads((ROOT / "schema" / "steven-protocol.v1.schema.json").read_text())
VALIDATOR = Draft202012Validator(SCHEMA)


def _load(kind):
    files = sorted((ROOT / "examples" / kind).glob("*.json"))
    assert files, f"no {kind} examples found"
    return [(f.name, json.loads(f.read_text())) for f in files]


def test_schema_is_valid_draft_2020_12():
    Draft202012Validator.check_schema(SCHEMA)


def test_valid_examples_pass():
    for name, msg in _load("valid"):
        errors = list(VALIDATOR.iter_errors(msg))
        assert not errors, f"{name}: {[e.message for e in errors]}"


def test_invalid_examples_fail():
    for name, msg in _load("invalid"):
        assert not VALIDATOR.is_valid(msg), f"{name} unexpectedly passed validation"


if __name__ == "__main__":
    failures = 0
    for t in (test_schema_is_valid_draft_2020_12, test_valid_examples_pass, test_invalid_examples_fail):
        try:
            t()
            print(f"PASS {t.__name__}")
        except AssertionError as e:
            failures += 1
            print(f"FAIL {t.__name__}: {e}")
    sys.exit(1 if failures else 0)
