#!/usr/bin/env python3
"""Regenerate design/index.md from legacy and DOD-addressed ADR frontmatter.

During the staged DOD migration, both layouts are indexed. New ADRs use
schema_version: 2 and a DOD path; legacy ADRs remain listed until converted.
The index itself is derived state and must never be edited by hand.

Usage: python scripts/gen-adr-index.py [--check]
  --check  exit 1 if index.md differs from generated output (CI mode).
"""
from __future__ import annotations

import io
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DESIGN = ROOT / "design"
INDEX = DESIGN / "index.md"

FM = re.compile(r"\A---\n(.*?)\n---\n", re.S)
FIELD = re.compile(r"^(\w+):\s*(.+?)\s*$", re.M)
DOD_COMPONENT = re.compile(r"^[ \t]+(domain|object|decision):[ \t]*([A-Za-z0-9._-]+)[ \t]*$")


def unquote(value: str) -> str:
    """`title: "…"` — strip one pair of wrapping quotes, keep inner ones."""
    value = value.strip()
    if len(value) >= 2 and value[0] == '"' and value[-1] == '"':
        return value[1:-1]
    return value


def frontmatter_block(path: Path) -> str | None:
    match = FM.match(io.open(path, encoding="utf-8").read())
    return match.group(1) if match else None


def parse_dod(block: str) -> tuple[str, str, str] | None:
    """Read the three canonical address components from the DOD mapping."""
    lines = block.splitlines()
    for index, line in enumerate(lines):
        if line.strip() != "dod:":
            continue
        components: dict[str, str] = {}
        for child in lines[index + 1 :]:
            if child and not child[0].isspace():
                break
            match = DOD_COMPONENT.match(child)
            if match:
                components[match.group(1)] = match.group(2)
        values = tuple(components.get(key, "") for key in ("domain", "object", "decision"))
        return values if all(values) else None
    return None


def collect() -> list[tuple[str, str, str, str]]:
    """ADR rows as (identity, relative path, title, status), sorted by identity."""
    rows: list[tuple[str, str, str, str]] = []
    seen_dod: set[str] = set()
    errors: list[str] = []

    for path in sorted(DESIGN.rglob("*.md")):
        if path.resolve() == INDEX.resolve():
            continue
        block = frontmatter_block(path)
        if block is None:
            continue
        fm = {key: unquote(value) for key, value in FIELD.findall(block)}
        if fm.get("type") != "ADR":
            continue

        relative = path.relative_to(DESIGN).as_posix()
        dod = parse_dod(block)
        if fm.get("schema_version") == "2":
            if dod is None:
                errors.append(f"{relative}: schema_version 2 requires dod.domain/object/decision")
                continue
            if "aliases" in fm or "id" in fm:
                errors.append(f"{relative}: DOD ADRs must not retain legacy id/aliases fields")
                continue
            identity = "/".join(dod)
            expected_path = identity + ".md"
            if relative != expected_path:
                errors.append(f"{relative}: DOD path must be {expected_path}")
                continue
            if identity in seen_dod:
                errors.append(f"{relative}: duplicate DOD identity {identity}")
                continue
            seen_dod.add(identity)
        else:
            identity = fm.get("id", "").strip() or path.stem

        title = fm.get("title", "").strip() or path.stem
        status = fm.get("status", "").strip() or "unknown"
        rows.append((identity, relative, title, status))

    if errors:
        raise ValueError("Invalid ADR index inputs:\n" + "\n".join(errors))
    return sorted(rows, key=lambda row: row[0].casefold())


def table_cell(value: str) -> str:
    return value.replace("|", "\\|").replace("\n", " ").strip()


def render(rows: list[tuple[str, str, str, str]]) -> str:
    lines = [
        "---",
        "type: Index",
        'title: "ADR index — dash-spec"',
        f'description: "Автоматический индекс ADR ({len(rows)} решений); генерируется scripts/gen-adr-index.py — не редактировать руками."',
        "tags: [adr, index, dashspec]",
        "language: ru-RU",
        "---",
        "",
        "# ADR index",
        "",
        "Производное состояние (OKF): список строится из frontmatter. Новые решения адресуются DOD;",
        "неперенесённые документы временно сохраняют старые идентификаторы.",
        "Запуск: `python scripts/gen-adr-index.py`; проверка: `python scripts/gen-adr-index.py --check`.",
        "",
        "| Identity | Title | Status |",
        "|----------|-------|--------|",
    ]
    lines.extend(
        f"| [{table_cell(identity)}]({relative}) | {table_cell(title)} | {table_cell(status)} |"
        for identity, relative, title, status in rows
    )
    return "\n".join(lines) + "\n"


def main() -> int:
    try:
        rows = collect()
    except ValueError as exc:
        print(str(exc), file=sys.stderr)
        return 1
    if not rows:
        print("no ADR files found", file=sys.stderr)
        return 1

    generated = render(rows)

    if INDEX.exists() and io.open(INDEX, encoding="utf-8").read() == generated:
        print(f"index.md up to date ({len(rows)} ADRs)")
        return 0
    if "--check" in sys.argv:
        print("index.md is out of date — run scripts/gen-adr-index.py", file=sys.stderr)
        return 1

    io.open(INDEX, "w", encoding="utf-8", newline="").write(generated)
    print(f"index.md regenerated: {len(rows)} ADRs")
    return 0


if __name__ == "__main__":
    sys.exit(main())
