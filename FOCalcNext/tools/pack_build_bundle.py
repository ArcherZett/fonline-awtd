#!/usr/bin/env python3
"""Packages FOCalcNext + FOLauncher + build_all.bat into a standalone Windows build zip."""

from pathlib import Path
import zipfile

ROOT = Path(__file__).resolve().parents[2]
OUT_ZIP = ROOT / "FOLauncher_FOCalcNext_BuildKit.zip"

SKIP_DIRS = {"bin", "obj", ".git", "__pycache__", "dist", "dist_calc"}
SKIP_LAUNCHER_FILES = {"FOCalcNext.exe"}


def normalize_crlf(data: bytes) -> bytes:
    text = data.replace(b"\r\n", b"\n").replace(b"\r", b"\n")
    return text.replace(b"\n", b"\r\n")


def fix_mojibake_name(name: str) -> str:
    try:
        fixed = name.encode("latin1").decode("utf-8")
        if any("\u0400" <= ch <= "\u04ff" for ch in fixed):
            return fixed
    except (UnicodeEncodeError, UnicodeDecodeError):
        pass
    return name


def main() -> None:
    if OUT_ZIP.exists():
        OUT_ZIP.unlink()

    added: list[str] = []
    seen_names: set[str] = set()

    def add_bytes(zf: zipfile.ZipFile, arcname: str, data: bytes) -> None:
        if arcname in seen_names:
            return
        zf.writestr(arcname, data)
        seen_names.add(arcname)
        added.append(arcname)

    def add_file(zf: zipfile.ZipFile, path: Path, arcname: str) -> None:
        if arcname in seen_names:
            return
        zf.write(path, arcname)
        seen_names.add(arcname)
        added.append(arcname)

    with zipfile.ZipFile(OUT_ZIP, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        # 1. Root build script & instructions (CRLF for Windows compatibility)
        bat_src = ROOT / "FOCalcNext" / "tools" / "build_all.bat"
        readme_src = ROOT / "FOCalcNext" / "tools" / "BUILD_README.txt"

        add_bytes(zf, "build_all.bat", normalize_crlf(bat_src.read_bytes()))
        add_bytes(zf, "BUILD_README.txt", normalize_crlf(readme_src.read_bytes()))

        # 2. FOCalcNext sources (skip build artifacts)
        calc_dir = ROOT / "FOCalcNext"
        for path in sorted(calc_dir.rglob("*")):
            if not path.is_file():
                continue
            rel = path.relative_to(ROOT)
            if any(part in SKIP_DIRS for part in rel.parts):
                continue
            # Avoid duplicating the root build_all.bat / BUILD_README.txt
            if path in (bat_src, readme_src):
                continue
            add_file(zf, path, rel.as_posix())

        # 3. FOLauncher sources & assets (skip stale prebuilt FOCalcNext.exe and deduplicate mojibake Cyrillic names)
        launcher_dir = ROOT / "FOLauncher"
        for path in sorted(launcher_dir.rglob("*")):
            if not path.is_file():
                continue
            rel = path.relative_to(ROOT)
            if rel.name in SKIP_LAUNCHER_FILES and len(rel.parts) == 2:
                continue
            fixed_parts = [fix_mojibake_name(p) for p in rel.parts]
            arcname = "/".join(fixed_parts)
            add_file(zf, path, arcname)

        # 4. TLAQuests/FOnlineQuestViewer sources (skip bin/obj) for step [4b] of build_all.bat
        tla_src_dir = ROOT / "TLAQuests" / "FOnlineQuestViewer"
        if tla_src_dir.is_dir():
            for path in sorted(tla_src_dir.rglob("*")):
                if not path.is_file():
                    continue
                rel = path.relative_to(ROOT)
                if any(part in SKIP_DIRS for part in rel.parts):
                    continue
                add_file(zf, path, rel.as_posix())

    # Verify zip integrity and key entries
    with zipfile.ZipFile(OUT_ZIP, "r") as zf:
        bad = zf.testzip()
        if bad is not None:
            raise RuntimeError(f"Corrupt zip entry: {bad}")
        raw_names = zf.namelist()
        assert len(raw_names) == len(set(raw_names)), "Duplicate entries detected in zip archive!"
        names = set(raw_names)
        assert "build_all.bat" in names, "Missing build_all.bat"
        assert "BUILD_README.txt" in names, "Missing BUILD_README.txt"
        assert "FOLauncher/PipBoy.cs" in names, "Missing FOLauncher/PipBoy.cs"
        assert "FOLauncher/strings.xml" in names, "Missing FOLauncher/strings.xml"
        assert "FOLauncher/abomb.ico" in names, "Missing FOLauncher/abomb.ico"
        assert "FOLauncher/bg.jpg" in names, "Missing FOLauncher/bg.jpg"
        assert "FOLauncher/FOCalcNext.exe" not in names, "Stale FOCalcNext.exe should not be bundled"
        assert "FOCalcNext/src/FOCalcNext.App/FOCalcNext.App.csproj" in names, "Missing FOCalcNext.App.csproj"
        assert "FOCalcNext/src/FOCalcNext.Core/Catalog/GameCatalog.cs" in names, "Missing GameCatalog.cs"
        assert "TLAQuests/FOnlineQuestViewer/FOnlineQuestViewer.csproj" in names, "Missing FOnlineQuestViewer.csproj"
        assert "<InformationalVersion>2.0</InformationalVersion>" in zf.read("FOCalcNext/src/FOCalcNext.App/FOCalcNext.App.csproj").decode("utf-8"), "Expected FOCalcNext 2.0 in bundled csproj"

        bat_bytes = zf.read("build_all.bat")
        assert b"\r\n" in bat_bytes and b"\n" not in bat_bytes.replace(b"\r\n", b""), "build_all.bat must use CRLF"
        assert all(b < 128 for b in bat_bytes), "build_all.bat must be pure ASCII for safe cmd.exe parsing"

    size_mb = OUT_ZIP.stat().st_size / (1024 * 1024)
    print(f"[PASS] Created {OUT_ZIP.name} ({size_mb:.2f} MB, {len(added)} files)")


if __name__ == "__main__":
    main()
