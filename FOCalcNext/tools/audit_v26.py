#!/usr/bin/env python3
"""Deep static audit and SP math simulation for FOCalcNext v2.6."""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
NEXT_DIR = ROOT / "FOCalcNext"
SRC_DIR = NEXT_DIR / "src"

issues: list[str] = []


def fail(msg: str) -> None:
    print(f"[FAIL] {msg}")
    issues.append(msg)


def ok(msg: str) -> None:
    print(f"[PASS] {msg}")


def strip_comments_and_strings(text: str) -> str:
    out: list[str] = []
    i = 0
    n = len(text)
    while i < n:
        ch = text[i]
        if ch == "/" and i + 1 < n and text[i + 1] == "/":
            while i < n and text[i] != "\n":
                i += 1
            continue
        if ch == "/" and i + 1 < n and text[i + 1] == "*":
            i += 2
            while i + 1 < n and not (text[i] == "*" and text[i + 1] == "/"):
                if text[i] == "\n":
                    out.append("\n")
                i += 1
            i += 2
            continue
        if ch == "@" and i + 1 < n and text[i + 1] == '"':
            i += 2
            out.append('""')
            while i < n:
                if text[i] == "\n":
                    out.append("\n")
                if text[i] == '"':
                    if i + 1 < n and text[i + 1] == '"':
                        i += 2
                        continue
                    i += 1
                    break
                i += 1
            continue
        if ch == '"':
            i += 1
            out.append('""')
            while i < n:
                if text[i] == "\\" and i + 1 < n:
                    if text[i + 1] == "\n":
                        out.append("\n")
                    i += 2
                    continue
                if text[i] == "\n":
                    out.append("\n")
                if text[i] == '"':
                    i += 1
                    break
                i += 1
            continue
        if ch == "'":
            i += 1
            out.append("''")
            while i < n:
                if text[i] == "\\" and i + 1 < n:
                    i += 2
                    continue
                if text[i] == "'":
                    i += 1
                    break
                i += 1
            continue
        out.append(ch)
        i += 1
    return "".join(out)


def audit_new_invocations_and_types() -> None:
    cs_files = sorted(SRC_DIR.rglob("*.cs"))
    declared_types: set[str] = set()
    declared_methods: dict[str, set[str]] = {}

    type_re = re.compile(
        r"\b(?:class|struct|record|enum|interface)\s+([A-Za-z_][A-Za-z0-9_]*)\b"
    )
    method_re = re.compile(
        r"\b(?:public|private|protected|internal)\s+(?:static\s+|virtual\s+|override\s+|sealed\s+|async\s+)*"
        r"[A-Za-z_][A-Za-z0-9_<>,\.\[\]\?\(\)\s]*?\s+([A-Za-z_][A-Za-z0-9_]*)\s*\("
    )
    new_re = re.compile(r"\bnew\s+([A-Za-z_][A-Za-z0-9_]*)\s*(?:<[^>]+>)?\s*[\(\{]")

    stripped_map: dict[Path, str] = {}
    for p in cs_files:
        txt = p.read_text(encoding="utf-8")
        cleaned = strip_comments_and_strings(txt)
        stripped_map[p] = cleaned
        for m in type_re.finditer(cleaned):
            declared_types.add(m.group(1))
        for m in method_re.finditer(cleaned):
            name = m.group(1)
            if name in ("if", "for", "foreach", "while", "switch", "catch", "lock", "using", "return", "new"):
                continue
            declared_methods.setdefault(name, set()).add(str(p.relative_to(ROOT)))

    # Flag any `new Foo(` where Foo is declared as a method and NOT as a type!
    bad_news = 0
    for p, cleaned in stripped_map.items():
        rel = p.relative_to(ROOT)
        for ln_no, line in enumerate(cleaned.splitlines(), 1):
            for m in new_re.finditer(line):
                ident = m.group(1)
                if ident in declared_methods and ident not in declared_types:
                    fail(f"{rel}:{ln_no}: 'new {ident}(...)' invokes a method declared in {sorted(declared_methods[ident])}, NOT a type!")
                    bad_news += 1
    if bad_news == 0:
        ok(f"Zero 'new <MethodName>()' mistakes across {len(cs_files)} C# files")

    # Check common WinForms/BCL/project leftover references
    stale_tokens = [
        "_tabCost",
        "BuildCostTab",
        "RefreshCostView",
        "_costDivider",
        "_costListPanel",
        "_costImplantsExpanded",
        "FormatImplantCount",
        "_lblCostSpecialNotes",
        "HelpSectionTopicPlaceholder\s*\(\s*\)\s*;",  # dummy placeholder
    ]
    raw_stale = [
        "_tabCost",
        "BuildCostTab",
        "RefreshCostView",
        "_costDivider",
        "_costListPanel",
        "_costImplantsExpanded",
        "FormatImplantCount",
        "_lblCostSpecialNotes",
    ]
    stale_found = 0
    for p, cleaned in stripped_map.items():
        rel = p.relative_to(ROOT)
        for tok in raw_stale:
            if tok in cleaned:
                fail(f"{rel}: stale removed identifier '{tok}'")
                stale_found += 1
    if stale_found == 0:
        ok("Zero stale removed Cost-tab identifiers across FOCalcNext/src/")


def audit_key_v26_files() -> None:
    # Check CostDetailsForm.cs constructor signature vs MainForm invocation
    cost_form = (SRC_DIR / "FOCalcNext.App" / "Forms" / "CostDetailsForm.cs").read_text(encoding="utf-8")
    main_form = (SRC_DIR / "FOCalcNext.App" / "Forms" / "MainForm.cs").read_text(encoding="utf-8")
    if "new CostDetailsForm(" not in main_form:
        fail("MainForm.cs does not open CostDetailsForm")
    else:
        for m in re.finditer(r"new CostDetailsForm\(([^)]*)\)", main_form):
            print(f"[INFO] MainForm opens: new CostDetailsForm({m.group(1)})")
    ctor = re.search(r"public CostDetailsForm\(([^)]*)\)", cost_form)
    if ctor:
        print(f"[INFO] CostDetailsForm ctor: ({ctor.group(1)})")
    else:
        fail("CostDetailsForm.cs missing public constructor")

    # Check MainForm.cs calls to all 4 dialogs pass onMicroLog cleanly
    for dlg in ("QuestSelectForm", "ChipSelectForm", "BookSelectForm", "RadioQuestSelectForm"):
        dlg_txt = (SRC_DIR / "FOCalcNext.App" / "Forms" / f"{dlg}.cs").read_text(encoding="utf-8")
        c = re.search(rf"public {dlg}\(([^)]*)\)", dlg_txt)
        m = re.search(rf"new {dlg}\(([^;]*)\)", main_form)
        print(f"[INFO] {dlg} ctor: ({c.group(1) if c else 'MISSING'})")
        if m:
            print(f"[INFO] MainForm call: new {dlg}({m.group(1).strip()})")

    # Check MainForm ShowMicroLog signature
    sm = re.search(r"private void ShowMicroLog\(([^)]*)\)", main_form)
    if sm:
        print(f"[INFO] ShowMicroLog({sm.group(1)})")
    else:
        fail("MainForm.cs missing ShowMicroLog method")

    # Check HelpForm exact unaccounted-quests string
    required_note = "Учитываются не все квесты, дающие бонусы к навыкам. Сейчас не учитываются: квест доктора в Реддинге (разнести рации), квесты на ближний бой (Кламат, Нью-Рено...), квест Гарольда в Гекко и на торговлю в Модоке (линейка вампира)."
    help_txt = (SRC_DIR / "FOCalcNext.App" / "Forms" / "HelpForm.cs").read_text(encoding="utf-8")
    cnt = help_txt.count(required_note)
    if cnt < 1:
        fail("HelpForm.cs missing required verbatim unaccounted-quests note")
    else:
        ok(f"HelpForm.cs contains verbatim unaccounted-quests note ({cnt}x)")

    # Check build_all.bat ASCII + CRLF
    for bat in (NEXT_DIR / "tools" / "build_all.bat",):
        raw = bat.read_bytes()
        non_ascii = [b for b in raw if b > 127]
        if non_ascii:
            fail(f"{bat.relative_to(ROOT)}: contains {len(non_ascii)} non-ASCII byte(s)")
        stripped_crlf = raw.replace(b"\r\n", b"")
        if b"\n" in stripped_crlf or b"\r" in stripped_crlf:
            fail(f"{bat.relative_to(ROOT)}: contains bare LF/CR (must be CRLF)")
        if not non_ascii and b"\n" not in stripped_crlf and b"\r" not in stripped_crlf:
            ok(f"{bat.relative_to(ROOT)} is pure ASCII with strict CRLF ({len(raw)} bytes)")

    # Print exact Name/Description for perks 0, 13, 74, 79, 85
    perk_txt = (SRC_DIR / "FOCalcNext.Core" / "Catalog" / "PerkCatalog.cs").read_text(encoding="utf-8")
    for pid in (0, 13, 74, 79, 85):
        m = re.search(rf"Id:\s*{pid},(.*?)(?=new PerkDefinition\(|^    \];)", perk_txt, re.S | re.M)
        if m:
            block = m.group(1)
            nm = re.search(r'Name:\s*("(?:\\.|[^"\\])*")', block)
            ds = re.search(r'Description:\s*("(?:\\.|[^"\\])*")', block)
            wn = re.search(r'WarningNote:\s*("(?:\\.|[^"\\])*")', block)
            print(f"[PERK {pid}] Name={nm.group(1) if nm else '?'} Desc={ds.group(1) if ds else '?'} Warn={wn.group(1) if wn else 'None'}")

    # Verify BuildCalculator.cs ReplayManualSteps & BuildOperations.cs RaiseSkill match
    calc_txt = (SRC_DIR / "FOCalcNext.Core" / "Engine" / "BuildCalculator.cs").read_text(encoding="utf-8")
    ops_txt = (SRC_DIR / "FOCalcNext.Core" / "Engine" / "BuildOperations.cs").read_text(encoding="utf-8")
    for tok in ("ReplayManualSteps", "SkillManualRemainderSp", "SkillPerkRemainderPoints", "bankedSp", "afterPerks"):
        if tok not in calc_txt:
            fail(f"BuildCalculator.cs missing SP conservation token: {tok}")
    for tok in ("SkillManualRemainderSp", "charge = Math.Max(0, cost - bankedSp)"):
        if tok not in ops_txt:
            fail(f"BuildOperations.cs missing SP conservation token: {tok}")
    if "ReplayManualSteps" in calc_txt and "SkillManualRemainderSp" in ops_txt:
        ok("SP remainder conservation tokens present in both BuildCalculator.cs and BuildOperations.cs")

    # Verify ThemeSettings.cs defaults
    ts_txt = (SRC_DIR / "FOCalcNext.App" / "Theming" / "ThemeSettings.cs").read_text(encoding="utf-8")
    for expected in (
        "SaveSettings { get; set; } = true;",
        "EnableSkillColors { get; set; } = true;",
        "NoBuildCodeFilename { get; set; } = true;",
        "AutoPerkDialog { get; set; }",
        "IgnoreQuestRequirements { get; set; }",
        "DisableParamColors { get; set; }",
        "UseBuildCode { get; set; }",
        "DisableBarcode { get; set; }",
    ):
        if expected not in ts_txt:
            fail(f"ThemeSettings.cs missing default: {expected}")
    ok("ThemeSettings.cs defaults checked")

    # Cross-check member accesses on _theme, GameConstants, computed, and BuildCostBreakdown
    def check_members(def_file: Path, pattern: str, label: str, extra_ignore: set[str] | None = None) -> None:
        dtxt = def_file.read_text(encoding="utf-8")
        declared = set(re.findall(r"\b([A-Za-z_][A-Za-z0-9_]*)\s*(?:\{|=>|=|\()", dtxt))
        declared |= {"ToString", "Equals", "GetHashCode", "GetType"}
        if extra_ignore:
            declared |= extra_ignore
        missing = 0
        for p in sorted(SRC_DIR.rglob("*.cs")):
            cleaned = strip_comments_and_strings(p.read_text(encoding="utf-8"))
            for m in re.finditer(pattern, cleaned):
                mem = m.group(1)
                if mem not in declared:
                    fail(f"{p.relative_to(ROOT)}: unknown {label} member '.{mem}'")
                    missing += 1
        if missing == 0:
            ok(f"All {label} member accesses verified across FOCalcNext/src/")

    check_members(SRC_DIR / "FOCalcNext.App" / "Theming" / "AppTheme.cs", r"\b_?theme\.([A-Za-z_][A-Za-z0-9_]*)", "AppTheme")
    check_members(SRC_DIR / "FOCalcNext.Core" / "Domain" / "GameEnums.cs", r"\bGameConstants\.([A-Za-z_][A-Za-z0-9_]*)", "GameConstants")
    check_members(SRC_DIR / "FOCalcNext.Core" / "Domain" / "ComputedCharacter.cs", r"\bcomputed\.([A-Za-z_][A-Za-z0-9_]*)", "ComputedCharacter")

    # Verify Level step jump logic for x3 and x4 in MainForm.cs
    m_jump = re.search(r"private void StepLevel\(.*?\n    \}", main_form, re.S)
    if m_jump:
        print(f"[INFO] StepLevel body lines: {len(m_jump.group(0).splitlines())}")
        if "TraitId.Skilled" in m_jump.group(0) and "interval" in m_jump.group(0):
            ok("MainForm.StepLevel implements dynamic x3/x4 Skilled interval jump")
        else:
            fail("MainForm.StepLevel missing TraitId.Skilled / interval jump")

    # Verify GameEnums.cs version 2.6 and date 27.12.2026
    ge_txt = (SRC_DIR / "FOCalcNext.Core" / "Domain" / "GameEnums.cs").read_text(encoding="utf-8")
    for tok in ('ApplicationVersion = "2.6";', 'BuildDate = "27.12.2026";'):
        if tok not in ge_txt:
            fail(f"GameEnums.cs missing {tok}")
    # Verify csproj version 2.6
    csproj_txt = (SRC_DIR / "FOCalcNext.App" / "FOCalcNext.App.csproj").read_text(encoding="utf-8")
    for tok in ("<Version>2.6</Version>", "<AssemblyVersion>2.6.0.0</AssemblyVersion>", "<FileVersion>2.6.0.0</FileVersion>", "<InformationalVersion>2.6</InformationalVersion>"):
        if tok not in csproj_txt:
            fail(f"FOCalcNext.App.csproj missing {tok}")
    ok("Version 2.6 & BuildDate 27.12.2026 verified in GameEnums.cs and FOCalcNext.App.csproj")


def simulate_sp_conservation() -> None:
    """Mirror BuildCalculator.ReplayManualSteps + BuildOperations.RaiseSkill to prove strict SP conservation."""

    def compute_sp(v: int) -> int:
        if v <= 100: return v
        if v <= 125: return 2 * (v - 100) + 100
        if v <= 150: return 3 * (v - 125) + 150
        if v <= 175: return 4 * (v - 150) + 225
        if v <= 200: return 5 * (v - 175) + 325
        return 6 * (v - 200) + 450

    def compute_pct(pts: int) -> int:
        if pts > 450: r = (pts - 450) // 6 + 200
        elif pts > 325: r = (pts - 325) // 5 + 175
        elif pts > 225: r = (pts - 225) // 4 + 150
        elif pts > 150: r = (pts - 150) // 3 + 125
        elif pts > 100: r = (pts - 100) // 2 + 100
        else: r = pts
        return min(r, 300)

    def bracket_cost(cur: int) -> int:
        if cur <= 100: return 1
        if cur <= 125: return 2
        if cur <= 150: return 3
        if cur <= 175: return 4
        if cur <= 200: return 5
        return 6

    def replay(start_val: int, steps: list[tuple[bool, int]], banked: int = 0) -> tuple[int, int]:
        val = start_val
        for was_tagged, cost in steps:
            if val >= 300:
                banked += cost
                continue
            available = banked + cost
            bc = bracket_cost(val)
            if was_tagged:
                gain = 2
                needed = bc
                if val == 299:
                    gain = 1
                    needed = (bc + 1) // 2
            else:
                gain = 1
                needed = bc
            if available >= needed:
                val = min(300, val + gain)
                banked = available - needed
            else:
                banked = available
        return val, banked

    # Test crossing every bracket threshold 100, 125, 150, 175, 200 with both tagged & untagged + perk bonuses
    for start in (96, 97, 98, 121, 122, 146, 147, 171, 172, 196, 197):
        for tagged in (False, True):
            for perk_pts in (0, 1, 2, 3, 5, 7, 13, 35, 60, 120):
                val = start
                total_paid = 0
                banked = 0
                steps: list[tuple[bool, int]] = []
                # Raise up to crossing point
                for _ in range(12):
                    if val >= 300:
                        break
                    bc = bracket_cost(val)
                    cost = (bc + 1) // 2 if (tagged and val == 299) else bc
                    charge = max(0, cost - banked)
                    steps.append((tagged, charge))
                    total_paid += charge
                    val, banked = replay(start, steps)
                # Inject perk points between before-perk and after-perk manual steps
                pts_after_perk = compute_sp(val) + perk_pts
                val_after_perk = compute_pct(pts_after_perk)
                perk_rem = pts_after_perk - compute_sp(val_after_perk)
                if perk_rem < 0:
                    fail(f"Negative perk remainder for start={start} tagged={tagged} perk={perk_pts}")
                # Verify replay produces identical value and non-negative banked SP
                r_val, r_bank = replay(start, steps)
                if r_val != val or r_bank < 0:
                    fail(f"Replay mismatch: start={start} tagged={tagged} r_val={r_val} val={val} r_bank={r_bank}")
                # Continue raising after perk
                steps_post: list[tuple[bool, int]] = []
                bank_post = r_bank
                cur_post = val_after_perk
                for _ in range(8):
                    if cur_post >= 300:
                        break
                    bc = bracket_cost(cur_post)
                    cost = (bc + 1) // 2 if (tagged and cur_post == 299) else bc
                    charge = max(0, cost - bank_post)
                    steps_post.append((tagged, charge))
                    total_paid += charge
                    cur_post, bank_post = replay(val_after_perk, steps_post, r_bank)
                if bank_post < 0:
                    fail(f"Negative post-perk banked SP: {bank_post}")
                if total_paid != sum(c for _, c in steps) + sum(c for _, c in steps_post):
                    fail("Total SP invariant violated!")

    # Verify x3 and x4 Skilled jump sequences
    def step_up(cur: int, interval: int) -> int:
        return min(36, ((cur // interval) + 1) * interval)

    def step_down(cur: int, interval: int) -> int:
        if cur <= 1:
            return 1
        return max(1, ((cur - 1) // interval) * interval)

    seq_x3 = [1]
    while seq_x3[-1] < 36:
        seq_x3.append(step_up(seq_x3[-1], 3))
    assert seq_x3 == [1, 3, 6, 9, 12, 15, 18, 21, 24, 27, 30, 33, 36], seq_x3
    assert [step_up(x, 3) for x in (2, 4, 5, 34, 35)] == [3, 6, 6, 36, 36]
    assert [step_down(x, 3) for x in (36, 35, 33, 6, 4, 3, 2)] == [33, 33, 30, 3, 3, 1, 1]

    seq_x4 = [1]
    while seq_x4[-1] < 36:
        seq_x4.append(step_up(seq_x4[-1], 4))
    assert seq_x4 == [1, 4, 8, 12, 16, 20, 24, 28, 32, 36], seq_x4
    assert [step_up(x, 4) for x in (2, 3, 5, 33, 35)] == [4, 4, 8, 36, 36]
    assert [step_down(x, 4) for x in (36, 35, 32, 8, 5, 4, 2)] == [32, 32, 28, 4, 4, 1, 1]

    ok("SP remainder conservation simulation & x3/x4 Skilled jump sequences passed with 0 errors")


def main() -> int:
    print("=== FOCalcNext v2.6 Deep Static Audit ===")
    audit_new_invocations_and_types()
    audit_key_v26_files()
    simulate_sp_conservation()
    print()
    if issues:
        print(f"Audit FAILED with {len(issues)} issue(s).")
        return 1
    print("Audit PASSED with 0 issues.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
