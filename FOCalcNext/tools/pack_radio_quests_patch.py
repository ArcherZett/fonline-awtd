#!/usr/bin/env python3
"""Packages all updated FOCalcNext files and refreshed build_all.bat into a drop-in patch zip."""

from pathlib import Path
import zipfile

ROOT = Path(__file__).resolve().parents[2]
OUT_ZIP = ROOT / "FOCalcNext_RadioQuests_Patch.zip"

PATCH_FILES = [
    "FOCalcNext/src/FOCalcNext.Core/Domain/GameEnums.cs",
    "FOCalcNext/src/FOCalcNext.Core/Domain/Definitions.cs",
    "FOCalcNext/src/FOCalcNext.Core/Domain/ComputedCharacter.cs",
    "FOCalcNext/src/FOCalcNext.Core/Catalog/GameCatalog.cs",
    "FOCalcNext/src/FOCalcNext.Core/Catalog/PerkCatalog.cs",
    "FOCalcNext/src/FOCalcNext.Core/Engine/BuildCalculator.cs",
    "FOCalcNext/src/FOCalcNext.Core/Engine/BuildOperations.cs",
    "FOCalcNext/src/FOCalcNext.Core/Engine/BuildSession.cs",
    "FOCalcNext/src/FOCalcNext.Core/Persistence/BuildCodeCodec.cs",
    "FOCalcNext/src/FOCalcNext.App/FOCalcNext.App.csproj",
    "FOCalcNext/src/FOCalcNext.App/Assets/abomb_green.ico",
    "FOCalcNext/src/FOCalcNext.App/Theming/AppIcon.cs",
    "FOCalcNext/src/FOCalcNext.App/Theming/AppTheme.cs",
    "FOCalcNext/src/FOCalcNext.App/Theming/ThemeSettings.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/BookSelectForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/BuildCodeForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/ChipSelectForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/PerkSelectForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/QuestSelectForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/RadioQuestSelectForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/SkillTagSelectForm.cs",
    "FOCalcNext/src/FOCalcNext.App/Forms/MainForm.cs",
    "FOCalcNext/tests/FOCalcNext.Core.Tests/Program.cs",
    "FOLauncher/PipBoy.cs",
    "FOLauncher/strings.xml",
    "FOLauncher/LS/FOnlineTLAQuestViewer.exe",
    "TLAQuests/FOnlineQuestViewer/FOnlineQuestViewer.csproj",
]


def normalize_crlf(data: bytes) -> bytes:
    return data.replace(b"\r\n", b"\n").replace(b"\r", b"\n").replace(b"\n", b"\r\n")


def main() -> None:
    if OUT_ZIP.exists():
        OUT_ZIP.unlink()

    bat_src = ROOT / "FOCalcNext" / "tools" / "build_all.bat"

    with zipfile.ZipFile(OUT_ZIP, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        zf.writestr("build_all.bat", normalize_crlf(bat_src.read_bytes()))
        for rel in PATCH_FILES:
            src = ROOT / rel
            if not src.is_file():
                raise FileNotFoundError(f"Missing patch file: {rel}")
            zf.write(src, rel)

    with zipfile.ZipFile(OUT_ZIP, "r") as zf:
        bad = zf.testzip()
        if bad is not None:
            raise RuntimeError(f"Corrupt zip entry: {bad}")
        names = zf.namelist()
        expected = ["build_all.bat"] + PATCH_FILES
        assert names == expected, f"Unexpected archive entries: {names}"

        bat_bytes = zf.read("build_all.bat")
        assert b"\r\n" in bat_bytes and b"\n" not in bat_bytes.replace(b"\r\n", b""), "build_all.bat must use CRLF"
        assert all(b < 128 for b in bat_bytes), "build_all.bat must be pure ASCII"
        assert b"--no-incremental" not in bat_bytes, "build_all.bat must NOT contain --no-incremental"

        cat = zf.read("FOCalcNext/src/FOCalcNext.Core/Catalog/GameCatalog.cs").decode("utf-8")
        assert 'new RadioQuestDefinition("rq_hp"' in cat, "Missing rq_hp"
        assert '"+48 ХП"' in cat, "Missing +48 ХП label"
        assert '"+8 рукопашный урон"' in cat, "Missing +8 melee radio quest bonus"
        assert '"Блокирует РК на резисты!"' in cat, "Missing rq_melee bold red warning"
        assert '"+35 к Легкому"' in cat, "Missing +35 combat radio quest bonus"
        assert '"+35 к Санитару"' in cat, "Missing +35 medicine radio quest bonus"
        assert '"+50 к ' not in cat, "Leftover +50 radio quest bonus in GameCatalog.cs"
        assert '"Красноречие"' in cat and '"Разговор"' not in cat, "Speech rename incomplete"
        assert "макс. здоровье" not in cat, "Leftover 'макс. здоровье' in GameCatalog.cs"
        assert "str_41" not in cat, "Leftover str_41 in GameCatalog.cs"
        assert "BypassAllRequirementsAtLevel: 2" in cat, "Missing Endurance level-2 bypass"
        for qn in ('"+5 ХП"', '"+3 ХП"', '"+10% ремонта"', '"+15% ремонта"', '"Книга советов Fallout"', '"бутылка пива"', '"Только при ПЕРВОМ диалоге"'):
            assert qn in cat, f"Missing quest entry {qn} in GameCatalog.cs"
        main_cs = zf.read("FOCalcNext/src/FOCalcNext.App/Forms/MainForm.cs").decode("utf-8")
        assert '"Читать выделенные"' in main_cs, "Missing 'Читать выделенные' button text"
        assert '"Опции"' in main_cs, "Missing 'Опции' button text"
        calc_cs = zf.read("FOCalcNext/src/FOCalcNext.Core/Engine/BuildCalculator.cs").decode("utf-8")
        assert "ComputeUnarmedMeleeBonus" in calc_cs, "Missing ComputeUnarmedMeleeBonus"
        csproj = zf.read("FOCalcNext/src/FOCalcNext.App/FOCalcNext.App.csproj").decode("utf-8")
        for tok in ("abomb_green.ico", "<InformationalVersion>1.9</InformationalVersion>", "1.9.0.0", "Exterra Project", "Арчер", "Калькулятор билдов для AWTD"):
            assert tok in csproj, f"Missing {tok} in FOCalcNext.App.csproj"
        pipboy = zf.read("FOLauncher/PipBoy.cs").decode("utf-8")
        assert "Квесты FOnline SDK" in pipboy and "FOnlineTLAQuestViewer.exe" in pipboy, "Missing SDK quests button in PipBoy.cs"
        strings_xml = zf.read("FOLauncher/strings.xml").decode("utf-8")
        assert "ВАЖНО. Часть или даже большинство этих квестов УСТАРЕЛО" in strings_xml, "Missing updated str_143 warning in strings.xml"

    size_kb = OUT_ZIP.stat().st_size / 1024
    print(f"[PASS] Created {OUT_ZIP.name} ({size_kb:.1f} KB, {len(expected)} files)")
    for rel in expected:
        print(f"  - {rel}")


if __name__ == "__main__":
    main()
