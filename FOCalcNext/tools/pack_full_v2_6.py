#!/usr/bin/env python3
"""Create full release archive FOCalcNext_v2.6_Full.zip (excluding bin/obj caches)."""

from __future__ import annotations

import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT_ZIP = ROOT / "FOCalcNext_v2.6_Full.zip"

SKIP_DIRS = {"bin", "obj", "__pycache__", ".git", ".vs"}
SKIP_SUFFIXES = {".pyc", ".pyo", ".user", ".suo"}


def should_skip(path: Path) -> bool:
    for part in path.parts:
        if part in SKIP_DIRS:
            return True
    if path.suffix.lower() in SKIP_SUFFIXES:
        return True
    return False


def main() -> int:
    if OUT_ZIP.exists():
        OUT_ZIP.unlink()

    build_bat = ROOT / "FOCalcNext" / "tools" / "build_all.bat"
    bat_bytes = build_bat.read_bytes()
    assert all(b <= 127 for b in bat_bytes), "build_all.bat must be pure ASCII"
    stripped = bat_bytes.replace(b"\r\n", b"")
    assert b"\n" not in stripped and b"\r" not in stripped, "build_all.bat must use strict CRLF"

    count = 0
    with zipfile.ZipFile(OUT_ZIP, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        # Root build_all.bat (ASCII + CRLF)
        zf.writestr("build_all.bat", bat_bytes)
        count += 1

        # patchnotes.md
        patchnotes = ROOT / "patchnotes.md"
        if patchnotes.is_file():
            zf.write(patchnotes, "patchnotes.md")
            count += 1

        # FOLauncher/strings.xml
        strings_xml = ROOT / "FOLauncher" / "strings.xml"
        if strings_xml.is_file():
            zf.write(strings_xml, "FOLauncher/strings.xml")
            count += 1

        # Full FOCalcNext/ tree (excluding bin/obj/__pycache__)
        fo_dir = ROOT / "FOCalcNext"
        for p in sorted(fo_dir.rglob("*")):
            if not p.is_file():
                continue
            rel = p.relative_to(ROOT)
            if should_skip(rel):
                continue
            zf.write(p, rel.as_posix())
            count += 1

    size_bytes = OUT_ZIP.stat().st_size
    print(f"Created {OUT_ZIP.name}: {count} files, {size_bytes:,} bytes ({size_bytes / 1024:.1f} KB)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
