#!/usr/bin/env python3
"""Create cumulative FOCalcNext_v2.5_Patch.zip containing all v2.1-v2.5 modified/added files."""

from __future__ import annotations

import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT_ZIP = ROOT / "FOCalcNext_v2.5_Patch.zip"

PATCH_FILES = [
    "FOCalcNext/src/FOCalcNext.Core/Domain/GameEnums.cs",
    "FOCalcNext/src/FOCalcNext.Core/Domain/Definitions.cs",
    "FOCalcNext/src/FOCalcNext.Core/Domain/CharacterBuildState.cs",
    "FOCalcNext/src/FOCalcNext.Core/Domain/ComputedCharacter.cs",
    "FOCalcNext/src/FOCalcNext.Core/Engine/SkillMath.cs",
    "FOCalcNext/src/FOCalcNext.Core/Engine/BuildCostCalculator.cs",
    "FOCalcNext/src/FOCalcNext.Core/Engine/BuildCalculator.cs",
    "FOCalcNext/src/FOCalcNext.Core/Engine/BuildOperations.cs",
    "FOCalcNext/src/FOCalcNext.Core/Engine/BuildSession.cs",
    "FOCalcNext/src/FOCalcNext.Core/Catalog/GameCatalog.cs",
    "FOCalcNext/src/FOCalcNext.Core/Catalog/PerkCatalog.cs",
    "FOCalcNext/src/FOCalcNext.Core/Catalog/MutationCatalog.cs",
    "FOCalcNext/src/FOCalcNext.Core/Catalog/DrugCatalog.cs",
    "FOCalcNext/src/FOCalcNext.Core/Persistence/BuildSerializer.cs",
    "FOCalcNext/src/FOCalcNext.Core/Persistence/BuildCodeCodec.cs",
    "FOCalcNext/src/FOCalcNext.Core/Persistence/BuildBarcodeCodec.cs",
    "FOCalcNext/src/FOCalcNext.Core/Persistence/BuildFileNameHelper.cs",
    "FOCalcNext/src/FOCalcNext.App/FOCalcNext.App.csproj",
    "FOCalcNext/src/FOCalcNext.App/Theming/ThemeSettings.cs",
    "FOCalcNext/src/FOCalcNext.App/Theming/AppTheme.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/CritTestForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/QuestSelectForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/ChipSelectForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/PerkSelectForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/PerkBrowserForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/HelpForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/RadioQuestSelectForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/MainForm.cs",
    "FOCalcNext/tools/build_all.bat",
    "FOCalcNext/tools/verify_parity.py",
    "FOLauncher/strings.xml",
]


def main() -> int:
    missing = [rel for rel in PATCH_FILES if not (ROOT / rel).is_file()]
    if missing:
        print("Missing files:")
        for rel in missing:
            print(f"  - {rel}")
        return 1

    bat_src = ROOT / "FOCalcNext/tools/build_all.bat"
    bat_raw = bat_src.read_text(encoding="utf-8")
    try:
        bat_raw.encode("ascii")
    except UnicodeEncodeError as exc:
        print(f"ERROR: build_all.bat contains non-ASCII character: {exc}")
        return 1
    bat_crlf = bat_raw.replace("\r\n", "\n").replace("\r", "\n").replace("\n", "\r\n").encode("ascii")

    if OUT_ZIP.exists():
        OUT_ZIP.unlink()

    with zipfile.ZipFile(OUT_ZIP, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        zf.writestr("build_all.bat", bat_crlf)
        for rel in PATCH_FILES:
            src = ROOT / rel
            if rel == "FOCalcNext/tools/build_all.bat":
                zf.writestr(rel, bat_crlf)
            else:
                zf.write(src, arcname=rel)

    with zipfile.ZipFile(OUT_ZIP, "r") as zf:
        bad = zf.testzip()
        if bad is not None:
            print(f"ERROR: Corrupted zip entry: {bad}")
            return 1
        names = zf.namelist()
        if len(names) != len(set(names)):
            print("ERROR: Duplicate entries detected in patch zip!")
            return 1
        if "build_all.bat" not in names:
            print("ERROR: Missing root build_all.bat!")
            return 1
        print(f"Created {OUT_ZIP.name}: {OUT_ZIP.stat().st_size:,} bytes, {len(names)} files")
        for n in names:
            print(f"  {n}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
