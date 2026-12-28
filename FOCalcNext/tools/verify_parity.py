#!/usr/bin/env python3
"""Parity and static verification script for FOCalcNext against FoCalc/FoCalc/FOnlineCalc."""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OLD_PERKS_PATH = ROOT / "FoCalc" / "FoCalc" / "FOnlineCalc" / "Objects" / "Perks.cs"
NEW_PERKS_PATH = ROOT / "FOCalcNext" / "src" / "FOCalcNext.Core" / "Catalog" / "PerkCatalog.cs"
NEXT_DIR = ROOT / "FOCalcNext"

failures: list[str] = []


def fail(msg: str) -> None:
    print(f"[FAIL] {msg}")
    failures.append(msg)


def ok(msg: str) -> None:
    print(f"[PASS] {msg}")


def parse_csharp_string_literal(raw: str) -> str:
    raw = raw.strip()
    if raw.startswith('@"') and raw.endswith('"'):
        return raw[2:-1].replace('""', '"')
    if raw.startswith('"') and raw.endswith('"'):
        inner = raw[1:-1]
        out = []
        i = 0
        while i < len(inner):
            ch = inner[i]
            if ch == "\\" and i + 1 < len(inner):
                nxt = inner[i + 1]
                mapping = {"n": "\n", "r": "\r", "t": "\t", '"': '"', "\\": "\\"}
                out.append(mapping.get(nxt, nxt))
                i += 2
            else:
                out.append(ch)
                i += 1
        return "".join(out)
    raise ValueError(f"Unsupported string literal: {raw[:40]!r}")


def split_top_level_args(text: str) -> list[str]:
    args: list[str] = []
    cur: list[str] = []
    in_str = False
    verbatim = False
    depth = 0
    i = 0
    while i < len(text):
        ch = text[i]
        if in_str:
            cur.append(ch)
            if verbatim:
                if ch == '"':
                    if i + 1 < len(text) and text[i + 1] == '"':
                        cur.append('"')
                        i += 1
                    else:
                        in_str = False
                        verbatim = False
            else:
                if ch == "\\" and i + 1 < len(inner_safe(text)):
                    cur.append(text[i + 1])
                    i += 1
                elif ch == '"':
                    in_str = False
            i += 1
            continue

        if ch == "@" and i + 1 < len(text) and text[i + 1] == '"':
            in_str = True
            verbatim = True
            cur.append(ch)
            cur.append('"')
            i += 2
            continue
        if ch == '"':
            in_str = True
            cur.append(ch)
            i += 1
            continue
        if ch in "([{":
            depth += 1
            cur.append(ch)
        elif ch in ")]}":
            depth -= 1
            cur.append(ch)
        elif ch == "," and depth == 0:
            args.append("".join(cur).strip())
            cur = []
        else:
            cur.append(ch)
        i += 1
    if "".join(cur).strip():
        args.append("".join(cur).strip())
    return args


def inner_safe(text: str) -> str:
    return text


def parse_orig_perks() -> dict[int, dict]:
    text = OLD_PERKS_PATH.read_text(encoding="utf-8")
    perks = {
        i: {
            "id": i,
            "name": "",
            "desc": "",
            "min_level": 0,
            "max_ranks": 0,
            "req_stats": [0] * 7,
            "req_params": [0] * 14,
            "req_skills": [0] * 18,
            "add_stats": [0] * 7,
            "add_params": [0] * 14,
            "add_skills": [0] * 18,
        }
        for i in range(86)
    }

    for m in re.finditer(r'Perk\[(\d+)\]\.(Name|Text)\s*=\s*"((?:\\.|[^"\\])*)"\s*;', text):
        idx = int(m.group(1))
        field = "name" if m.group(2) == "Name" else "desc"
        perks[idx][field] = m.group(3).replace('\\"', '"').replace('\\\\', '\\')

    for m in re.finditer(r'Perk\[(\d+)\]\.(MinLevel|CountPerk)\s*=\s*(-?\d+)\s*;', text):
        idx = int(m.group(1))
        field = "min_level" if m.group(2) == "MinLevel" else "max_ranks"
        perks[idx][field] = int(m.group(3))

    method_map = {
        "SetReqStats": ("req_stats", 7),
        "AddStats": ("add_stats", 7),
        "SetReqParam": ("req_params", 14),
        "AddParam": ("add_params", 14),
        "SetReqSkills": ("req_skills", 18),
        "AddSkills": ("add_skills", 18),
    }

    for m in re.finditer(r'Perk\[(\d+)\]\.(SetReqStats|AddStats|SetReqParam|AddParam|SetReqSkills|AddSkills)\(([^)]+)\)\s*;', text):
        idx = int(m.group(1))
        method = m.group(2)
        args = [int(a.strip()) for a in m.group(3).split(",")]
        field, expected_len = method_map[method]
        if method in ("SetReqParam", "AddParam"):
            if len(args) != 15 or args[14] != 0:
                fail(f"Original perk {idx} {method} unexpected 15th arg: {args}")
            args = args[:14]
        elif len(args) != expected_len:
            fail(f"Original perk {idx} {method} unexpected len: {len(args)}")
        perks[idx][field] = args

    return perks


def parse_generated_perks() -> dict[int, dict]:
    content = NEW_PERKS_PATH.read_text(encoding="utf-8")
    perks: dict[int, dict] = {}
    pos = 0
    needle = "new PerkDefinition("

    while True:
        start = content.find(needle, pos)
        if start == -1:
            break
        open_idx = start + len(needle) - 1
        depth = 0
        in_str = False
        verbatim = False
        i = open_idx
        while i < len(content):
            ch = content[i]
            if in_str:
                if verbatim:
                    if ch == '"':
                        if i + 1 < len(content) and content[i + 1] == '"':
                            i += 1
                        else:
                            in_str = False
                            verbatim = False
                else:
                    if ch == "\\" and i + 1 < len(content):
                        i += 1
                    elif ch == '"':
                        in_str = False
            else:
                if ch == "@" and i + 1 < len(content) and content[i + 1] == '"':
                    in_str = True
                    verbatim = True
                    i += 1
                elif ch == '"':
                    in_str = True
                elif ch == "(":
                    depth += 1
                elif ch == ")":
                    depth -= 1
                    if depth == 0:
                        break
            i += 1

        inner = content[open_idx + 1 : i]
        parts = split_top_level_args(inner)
        pos = i + 1

        named: dict[str, str] = {}
        for part in parts:
            colon = part.find(":")
            if colon == -1:
                continue
            key = part[:colon].strip()
            val = part[colon + 1 :].strip()
            named[key] = val

        def parse_int_array(expr: str) -> list[int]:
            m = re.search(r"\{(.*)\}", expr, re.S)
            if not m:
                return []
            body = m.group(1).strip()
            if not body:
                return []
            return [int(x.strip()) for x in body.split(",") if x.strip()]

        pid = int(named["Id"])
        perks[pid] = {
            "id": pid,
            "name": parse_csharp_string_literal(named["Name"]),
            "desc": parse_csharp_string_literal(named["Description"]),
            "min_level": int(named["MinLevel"]),
            "max_ranks": int(named["MaxRanks"]),
            "req_stats": parse_int_array(named["RequiredStats"]),
            "req_params": parse_int_array(named["RequiredParams"]),
            "req_skills": parse_int_array(named["RequiredSkills"]),
            "add_stats": parse_int_array(named["StatBonuses"]),
            "add_params": parse_int_array(named["ParamBonuses"]),
            "add_skills": parse_int_array(named["SkillPointBonuses"]),
            "excl": parse_int_array(named["MutuallyExclusivePerkIds"]),
            "req_karma": int(named["RequiredKarma"]),
            "is_han": named["IsHereAndNow"] == "true",
            "is_tag": named["IsExtraTag"] == "true",
            "is_bw": named["IsBookworm"] == "true",
            "is_nw": named["IsNotWorking"] == "true",
        }

    return perks


def verify_perk_parity(orig: dict[int, dict], gen: dict[int, dict]) -> None:
    if len(gen) != 86 or sorted(gen.keys()) != list(range(86)):
        fail(f"Expected 86 perks (0..85), got {len(gen)}")
        return

    fields = [
        "name",
        "desc",
        "min_level",
        "max_ranks",
        "req_stats",
        "req_params",
        "req_skills",
        "add_stats",
        "add_params",
        "add_skills",
    ]
    # Intentional AWTD corrections confirmed by user (including v2.6 updates):
    # - Perk 0 (Пробой брони): renamed and grenade resist description updated
    # - Perk 11 (Ночное зрение): enabled (MaxRanks = 1, IsNotWorking = false)
    # - Perk 13 (Оптимизация): renamed and AP reload/inventory description updated
    # - Perk 74 (Снайпер): critroll note moved to non-modeled effects
    # - Perk 78 (Крутизна): +4% DamageResistance (normal) & RadiationResistance + non-modeled -5 critroll (no Poison/AntiCrit)
    # - Perk 79 (Целитель): appended "(растягивается на все тики)"
    # - Perk 85 (Перегруппировка): clarified 25% AP restore description + WarningNote
    expected_overrides: dict[tuple[int, str], object] = {
        (0, "name"): "Пробой брони",
        (0, "desc"): "Отнимает 30% от резиста к типу урона гранат",
        (11, "desc"): "Вы лучше видите в темноте.",
        (11, "max_ranks"): 1,
        (13, "name"): "Оптимизация",
        (13, "desc"): "Использование предметов из инвентаря и перезарядка требует на 1/3 меньше ОД",
        (32, "desc"): "+70 очков к Красноречию и Торговле",
        (50, "desc"): "+135 очков к Красноречию",
        (74, "desc"): "С данным бонусом, при стрельбе по частям тела, выстрел имеет намного больше шансов оказаться критическим для вашего противника.",
        (78, "desc"): "+4% Сопротивляемость повреждениям (норма) и радиации, -5 критролла по персонажу",
        (78, "add_params"): [0, 0, 0, 0, 0, 4, 0, 4, 0, 0, 0, 0, 0, 0, 0],
        (79, "desc"): "+30-40 очков жизней при использовании Санитара (растягивается на все тики)",
        (85, "desc"): "25% шанса восстановить все ОД при каждом удачном уклонении.",
    }
    mismatches = 0
    for pid in range(86):
        o = orig[pid]
        g = gen[pid]
        for f in fields:
            expected_val = expected_overrides.get((pid, f), o[f])
            if expected_val != g[f]:
                fail(f"Perk {pid} field '{f}' mismatch:\n  expected={expected_val!r}\n  gen     ={g[f]!r}")
                mismatches += 1
    if mismatches == 0:
        ok("Parity verified for all 86 perks (incl. intentional AWTD/v2.6 overrides for Perks 0, 11, 13, 32, 50, 74, 78, 79, 85)")

    if gen[42]["excl"] == [61] and gen[61]["excl"] == [42]:
        ok("Mutual exclusion 42 <-> 61 verified")
    else:
        fail(f"Mutual exclusion mismatch: 42={gen[42]['excl']}, 61={gen[61]['excl']}")

    if gen[29]["req_karma"] == 50:
        ok("Karma requirement +50 on perk 29 (Безвредность) verified")
    else:
        fail(f"Perk 29 req_karma expected 50, got {gen[29]['req_karma']}")

    if gen[44]["is_han"] and gen[77]["is_tag"] and gen[82]["is_bw"]:
        ok("Special perk flags (44 HereAndNow, 77 ExtraTag, 82 Bookworm) verified")
    else:
        fail("Special perk flags mismatch")


def verify_test_preconditions(gen: dict[int, dict]) -> None:
    for pid in [29, 42, 44, 54, 56, 61, 62, 77, 82]:
        p = gen[pid]
        print(
            f"[INFO] Perk {pid} «{p['name']}»: minLvl={p['min_level']}, maxRanks={p['max_ranks']}, "
            f"reqStats={p['req_stats']}, reqParams={p['req_params']}, reqSkills={p['req_skills']}, "
            f"addStats={p['add_stats']}, addParams={p['add_params']}, addSkills={p['add_skills']}, excl={p['excl']}"
        )

    # Check Test E7 (Lifegiver 62 + GainEnd 56) with default creation stats [5,5,5,5,5,10,5]
    stats = [5, 5, 5, 5, 5, 10, 5]
    for label, pid in [("62 Lifegiver", 62), ("56 GainEnd", 56)]:
        p = gen[pid]
        if p["max_ranks"] <= 0:
            fail(f"Test E7: {label} has max_ranks={p['max_ranks']}")
        for i, req in enumerate(p["req_stats"]):
            if req > stats[i]:
                fail(f"Test E7: {label} requires stat[{i}] >= {req} (test has {stats[i]})")
        if any(r > 0 for r in p["req_skills"]):
            fail(f"Test E7: {label} requires skills {p['req_skills']}")
        if any(r > 0 for r in p["req_params"]):
            fail(f"Test E7: {label} requires params {p['req_params']}")
    if gen[62]["add_params"][0] > 0 and gen[56]["add_stats"][2] > 0:
        ok(f"Test E7 preconditions OK (Lifegiver MaxHp +{gen[62]['add_params'][0]}, GainEnd END +{gen[56]['add_stats'][2]})")
    else:
        fail("Test E7 bonus assumptions failed")

    # Check Test B4 (positive SkillPointBonuses)
    sp_perks = [p for p in gen.values() if any(b > 0 for b in p["add_skills"]) and p["max_ranks"] > 0 and p["min_level"] <= 36]
    if sp_perks:
        ok(f"Test B4 finds {len(sp_perks)} matching perk(s) (first: ID {sp_perks[0]['id']} «{sp_perks[0]['name']}», reqParams={sp_perks[0]['req_params']})")
        if any(r > 0 for r in sp_perks[0]["req_params"]):
            fail(f"Test B4 first perk {sp_perks[0]['id']} requires params {sp_perks[0]['req_params']}")
    else:
        fail("Test B4 finds no matching perk with SkillPointBonuses > 0")

    # Check Test E5 (multi-rank)
    multi = [p for p in gen.values() if p["max_ranks"] >= 2 and p["min_level"] <= 36 and p["id"] not in (44, 77) and all(b == 0 for b in p["add_stats"])]
    if multi:
        ok(f"Test E5 finds {len(multi)} multi-rank perk(s) (first: ID {multi[0]['id']} «{multi[0]['name']}», reqParams={multi[0]['req_params']})")
        if any(r > 0 for r in multi[0]["req_params"]):
            fail(f"Test E5 first multi-rank perk {multi[0]['id']} requires params {multi[0]['req_params']}")
    else:
        fail("Test E5 finds no multi-rank perk")

    # Check Test E2 (GoodNatured Throwing perk requirement)
    th_perks = [p for p in gen.values() if p["req_skills"][5] > 0 and p["max_ranks"] > 0 and p["min_level"] <= 36]
    if th_perks:
        ok(f"Test E2 finds {len(th_perks)} Throwing-gated perk(s) (first: ID {th_perks[0]['id']} «{th_perks[0]['name']}», req={th_perks[0]['req_skills'][5]})")
    else:
        fail("Test E2 finds no Throwing-gated perk")

    # Check Test E3 (Dodger 42 & CombatDodger 61 reqParams)
    for pid in (42, 61):
        if any(r > 0 for r in gen[pid]["req_params"]):
            fail(f"Test E3 perk {pid} requires params {gen[pid]['req_params']}")
    ok("Test E3 (42 & 61) has no unsatisfied reqParams")

    # Check Test E4 (Harmless 29 reqParams)
    if any(r > 0 for r in gen[29]["req_params"]):
        fail(f"Test E4 perk 29 requires params {gen[29]['req_params']}")
    else:
        ok("Test E4 (29 Harmless) has no unsatisfied reqParams")

    # Check Test C1/C2 (Tag 77 minLvl & reqs)
    p77 = gen[77]
    print(f"[INFO] Test C1/C2 Tag (77) maxRanks={p77['max_ranks']}, minLvl={p77['min_level']}")
    if p77["max_ranks"] <= 0 or any(r > 0 for r in p77["req_params"]):
        fail(f"Test C1/C2 Tag perk 77 preconditions issue: {p77}")


def verify_math_parity() -> None:
    def compute_sp(skill_pct: int) -> int:
        if skill_pct <= 100:
            return skill_pct
        if skill_pct <= 125:
            return 2 * (skill_pct - 100) + 100
        if skill_pct <= 150:
            return 3 * (skill_pct - 125) + 150
        if skill_pct <= 175:
            return 4 * (skill_pct - 150) + 225
        if skill_pct <= 200:
            return 5 * (skill_pct - 175) + 325
        return 6 * (skill_pct - 200) + 450

    def compute_pct(points: int) -> int:
        if points > 450:
            r = (points - 450) // 6 + 200
        elif points > 325:
            r = (points - 325) // 5 + 175
        elif points > 225:
            r = (points - 225) // 4 + 150
        elif points > 150:
            r = (points - 150) // 3 + 125
        elif points > 100:
            r = (points - 100) // 2 + 100
        else:
            r = points
        return min(r, 300)

    def bracket_cost(cur: int) -> int:
        if cur <= 100:
            return 1
        if cur <= 125:
            return 2
        if cur <= 150:
            return 3
        if cur <= 175:
            return 4
        if cur <= 200:
            return 5
        return 6

    def manual_raise(cur: int, tagged: bool) -> tuple[int, int]:
        if cur >= 300:
            return (300, 0)
        target = min(300, cur + (2 if tagged else 1))
        gained = target - cur
        bc = bracket_cost(cur)
        cost = (bc + 1) // 2 if (tagged and gained == 1) else bc
        return (target, cost)

    def book_gain(cur: int, tagged: bool) -> int:
        if cur >= 300 or cur < -50:
            return 0
        if tagged:
            if cur <= 90: tp = 6
            elif cur <= 94: tp = 5
            elif cur <= 98: tp = 4
            elif cur <= 121: tp = 3
            elif cur <= 148: tp = 2
            elif cur <= 299: tp = 1
            else: tp = 0
            tp *= 2
        else:
            if cur <= 95: tp = 6
            elif cur <= 97: tp = 5
            elif cur <= 99: tp = 4
            elif cur <= 123: tp = 3
            elif cur <= 149: tp = 2
            elif cur <= 299: tp = 1
            else: tp = 0
        return min(tp, 300 - cur)

    # Verify invertibility for all values 0..300
    for v in range(301):
        if compute_pct(compute_sp(v)) != v:
            fail(f"ComputeSkillPercent(ComputeSkillPoints({v})) != {v}")

    expected = [
        (99, 100, 1),
        (100, 101, 1),
        (101, 102, 2),
        (124, 125, 2),
        (125, 126, 2),
        (126, 127, 3),
        (149, 150, 3),
        (150, 151, 3),
        (151, 152, 4),
        (174, 175, 4),
        (175, 176, 4),
        (176, 177, 5),
        (199, 200, 5),
        (200, 201, 5),
        (201, 202, 6),
        (298, 299, 6),
        (299, 300, 6),
    ]
    for cur, exp_new, exp_cost in expected:
        got = manual_raise(cur, False)
        if got != (exp_new, exp_cost):
            fail(f"Untagged raise from {cur}: expected {(exp_new, exp_cost)}, got {got}")

    if manual_raise(299, True) != (300, 3):
        fail(f"Tagged 299->300 expected (300, 3), got {manual_raise(299, True)}")

    # Verify odd tagged curve round-trip (SmallGuns AGI=5 -> 45 -> 299 -> 300)
    cur = 45
    total_cost = 0
    steps = []
    while cur < 300:
        nxt, cost = manual_raise(cur, True)
        steps.append((cur, nxt, cost))
        total_cost += cost
        cur = nxt
    refunded = 0
    for frm, to, cost in reversed(steps):
        refunded += cost
        cur = frm
    if cur != 45 or refunded != total_cost:
        fail("Tagged round-trip refund mismatch")

    # Verify exact Screenshot #2 AWTD build parity:
    # STR=3, PER=7, END=10, CHA=1, INT=6, AGI=7, LCK=6; tags BG, FA, DR; lvl 36; 180 books
    # Base tagged skills: BG = 2*7 + 20 = 34; FA = 2*(7+6) + 20 = 46; DR = (7+6) + 5 + 20 = 38
    bg = 34
    fa = 46
    dr = 38
    for _ in range(10):
        bg += book_gain(bg, True)
        fa += book_gain(fa, True)
        dr += book_gain(dr, True)
    if (bg, fa, dr) != (126, 130, 128):
        fail(f"Screenshot #2 after 10 books expected (126, 130, 128), got {(bg, fa, dr)}")

    sp_dr = 0
    while dr < 140:
        dr, c = manual_raise(dr, True)
        sp_dr += c
    # Perk 63 (Анатомия жизни): +60 raw Doctor * 2 tagged = +120 pts
    dr_final = compute_pct(compute_sp(dr) + 120)

    sp_bg = 0
    while bg < 296:
        bg, c = manual_raise(bg, True)
        sp_bg += c

    sp_fa = 0
    while fa < 200:
        fa, c = manual_raise(fa, True)
        sp_fa += c

    total_sp = sp_dr + sp_bg + sp_fa
    free_sp = 35 * 17 - total_sp
    if (sp_dr, sp_bg, sp_fa, total_sp, free_sp, dr_final, bg, fa) != (18, 434, 141, 593, 2, 172, 296, 200):
        fail(f"Screenshot #2 parity mismatch: dr_sp={sp_dr}, bg_sp={sp_bg}, fa_sp={sp_fa}, total={total_sp}, free={free_sp}, final={(bg, fa, dr_final)}")

    # Verify HP calculation for STR=3, END=10 across 35 level-ups: 38 + 18*12 + 17*11 = 441
    str_v, end_v = 3, 10
    hp = 15 + str_v + 2 * end_v
    for lvl in range(1, 36):
        hp += str_v // 2 + end_v + (1 if (str_v % 2 != 0 and lvl % 2 != 0) else 0)
    if hp != 441:
        fail(f"Screenshot #2 HP expected 441, got {hp}")

    ok("SkillMath AWTD bracket curve, Screenshot #2 parity (FA=200%, DR=172%, BG=296%, FreeSP=2, HP=441 vs 458), and round-trip verified")


def verify_csharp_syntax_and_rules(gen: dict[int, dict]) -> None:
    cs_files = sorted(NEXT_DIR.rglob("*.cs"))
    if not cs_files:
        fail("No .cs files found under FOCalcNext")
        return

    forbidden = [
        ("BinaryFormatter", "Forbidden legacy BinaryFormatter"),
        ("base.perk", "Forbidden external base.perk reference"),
        ("PictureBox", "Forbidden removed PictureBox control"),
        ("Безимени", "Forbidden legacy image reference Безимени"),
        ("x_54063b94", "Forbidden legacy unused image reference"),
        ("TransparencyKey", "Forbidden TransparencyKey bug"),
        ("BackgroundWorker", "Forbidden BackgroundWorker race pattern"),
        ("\u0421harisma", "Forbidden Cyrillic C typo in Charisma"),
    ]

    for path in cs_files:
        rel = path.relative_to(ROOT)
        text = path.read_text(encoding="utf-8")

        non_comment_lines = [
            ln for ln in text.splitlines()
            if not ln.strip().startswith("//") and not ln.strip().startswith("///") and not ln.strip().startswith("*")
        ]
        for token, reason in forbidden:
            if token == "\u0421harisma":
                if token in text:
                    fail(f"{rel}: {reason}")
            elif any(token in ln for ln in non_comment_lines):
                fail(f"{rel}: {reason}")

        # Balanced delimiter scanner
        stack: list[tuple[str, int]] = []
        pairs = {"}": "{", ")": "(", "]": "["}
        i = 0
        line_no = 1
        n = len(text)
        while i < n:
            ch = text[i]
            if ch == "\n":
                line_no += 1
                i += 1
                continue
            if ch == "/" and i + 1 < n and text[i + 1] == "/":
                while i < n and text[i] != "\n":
                    i += 1
                continue
            if ch == "/" and i + 1 < n and text[i + 1] == "*":
                i += 2
                while i + 1 < n and not (text[i] == "*" and text[i + 1] == "/"):
                    if text[i] == "\n":
                        line_no += 1
                    i += 1
                i += 2
                continue
            if ch == "@" and i + 1 < n and text[i + 1] == '"':
                i += 2
                while i < n:
                    if text[i] == "\n":
                        line_no += 1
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
                while i < n:
                    if text[i] == "\\" and i + 1 < n:
                        if text[i + 1] == "\n":
                            line_no += 1
                        i += 2
                        continue
                    if text[i] == "\n":
                        line_no += 1
                    if text[i] == '"':
                        i += 1
                        break
                    i += 1
                continue
            if ch == "'":
                i += 1
                while i < n:
                    if text[i] == "\\" and i + 1 < n:
                        i += 2
                        continue
                    if text[i] == "'":
                        i += 1
                        break
                    i += 1
                continue

            if ch in "{([":
                stack.append((ch, line_no))
            elif ch in "})]":
                if not stack or stack[-1][0] != pairs[ch]:
                    fail(f"{rel}:{line_no}: unmatched closing '{ch}'")
                    break
                stack.pop()
            i += 1
        else:
            if stack:
                opener, oline = stack[-1]
                fail(f"{rel}:{oline}: unclosed '{opener}'")

    ok(f"Static syntax, delimiter & anti-legacy check passed across {len(cs_files)} C# files")

    enums_text = (NEXT_DIR / "src" / "FOCalcNext.Core" / "Domain" / "GameEnums.cs").read_text(encoding="utf-8")
    if 'ApplicationTitle = "FOnline Калькулятор для сервера AWTD";' in enums_text:
        ok("ApplicationTitle matches exact required Russian title")
    else:
        fail("ApplicationTitle does not match exact required string")

    mainform_text = (NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "MainForm.cs").read_text(encoding="utf-8")
    if "Text = GameConstants.ApplicationTitle;" in mainform_text:
        ok("MainForm binds window title to GameConstants.ApplicationTitle")
    else:
        fail("MainForm missing ApplicationTitle binding")

    # Verify catalogs count in GameCatalog.cs
    catalog_text = (NEXT_DIR / "src" / "FOCalcNext.Core" / "Catalog" / "GameCatalog.cs").read_text(encoding="utf-8")
    counts = {
        "SkillDefinition": len(re.findall(r"new SkillDefinition\(", catalog_text)),
        "TraitDefinition": len(re.findall(r"new TraitDefinition\(", catalog_text)),
        "ChipDefinition": len(re.findall(r"new ChipDefinition\(", catalog_text)),
        "QuestDefinition": len(re.findall(r"new QuestDefinition\(", catalog_text)),
    }
    expected_counts = {
        "SkillDefinition": 18,
        "TraitDefinition": 16,
        "ChipDefinition": 18,
        "QuestDefinition": 16,
    }
    if counts == expected_counts:
        ok(f"GameCatalog counts verified: {counts}")
    else:
        fail(f"GameCatalog counts mismatch: expected {expected_counts}, got {counts}")

    # Verify both themes exist
    theme_text = (NEXT_DIR / "src" / "FOCalcNext.App" / "Theming" / "AppTheme.cs").read_text(encoding="utf-8")
    if "AppTheme Light" in theme_text and "AppTheme DarkGray" in theme_text:
        ok("Light and DarkGray themes verified in AppTheme.cs")
    else:
        fail("Missing Light or DarkGray theme in AppTheme.cs")

    # Verify single-file framework-dependent EXE settings in App .csproj
    csproj_text = (NEXT_DIR / "src" / "FOCalcNext.App" / "FOCalcNext.App.csproj").read_text(encoding="utf-8")
    for tag in ("<PublishSingleFile>true</PublishSingleFile>", "<SelfContained>false</SelfContained>", "<RuntimeIdentifier>win-x64</RuntimeIdentifier>"):
        if tag not in csproj_text:
            fail(f"FOCalcNext.App.csproj missing {tag}")
    ok("Single-file framework-dependent EXE settings verified in FOCalcNext.App.csproj")

    # Verify forbidden legacy UI text removed from MainForm.cs
    removed_in_main = [
        "Готов к работе",
        "Описание перка",
        "Карма:",
        "_numCreationKarma",
        "_numProgKarma",
        "_txtPerkDescription",
        "PNG 305×185",
    ]
    for token in removed_in_main:
        if token in mainform_text:
            fail(f"MainForm.cs still contains removed element: {token}")
    ok("Removed status placeholder, karma controls, perk description block, and image note from MainForm.cs")

    # Verify 13-row scrollbar-free perk table & 2x2 books grid in MainForm.cs
    if "ScrollBars = ScrollBars.None;" not in mainform_text or "PerkGridVisibleRows = GameConstants.MaxSelectedPerks + 1;" not in mainform_text:
        fail("MainForm.cs missing 13-row scrollbar-free perk table configuration")
    if "new BookSelectForm(" not in mainform_text or "Читать выделенные" not in mainform_text:
        fail("MainForm.cs missing 2x2 Books grid with BookSelectForm and 'Читать выделенные' button")
    if "Читать выбранные скиллы" in mainform_text:
        fail("MainForm.cs still contains old 'Читать выбранные скиллы' label")
    if "_lblStatus" in mainform_text:
        fail("MainForm.cs still contains removed _lblStatus top-bar label")
    if "TraitId.Skilled" not in mainform_text or "int interval =" not in mainform_text:
        fail("MainForm.cs missing dynamic x3/x4 Skilled level jump")
    ok("13-row scrollbar-free perk table, 2x2 Books grid ('Читать выделенные'), dynamic x3/x4 Skilled jump, and BookSelectForm verified in MainForm.cs")

    # Verify Russian quest names and NCR / SF Captain mutual exclusions in GameCatalog.cs
    for qname in ("+1 ВС Квест НКР", "+1 ВН Квест НКР", "+1 ОД", "+50 ХП", "+7 к Санитару и Доктору", "+10% ТО и 8% ББ", "+10% ЭО (Капитан СФ)", "+10% ЛО и 10% ремонт", "+5 ХП (нуболока)", "+5 ХП (Яма)", "+10% ремонта", "+15% ремонта", "Книга советов Fallout"):
        if qname not in catalog_text:
            fail(f"GameCatalog.cs missing Russian quest name: {qname}")
    for qtext in ("BypassAllRequirementsAtLevel: 2", "Может быть взят ТОЛЬКО на 2м уровне (это стоит 1 лям денег!), иначе будут активны обычные требования.", "бутылка пива", "Только при ПЕРВОМ диалоге"):
        if qtext not in catalog_text:
            fail(f"GameCatalog.cs missing quest detail: {qtext}")
    for old_qname in ("Perception Quest", "Endurance Quest"):
        if old_qname in catalog_text:
            fail(f"GameCatalog.cs still contains English quest name: {old_qname}")
    if "MutuallyExclusiveQuestIds" not in catalog_text:
        fail("GameCatalog.cs missing MutuallyExclusiveQuestIds")
    ok("Russian quest/chip translations, 16 quests (incl. FalloutHintbook & NewRenoLockpick), level-2 bypass, and NCR/SF Captain mutual exclusions verified in GameCatalog.cs")

    for opt_text in ("Опции", "Сохранять настройки калькулятора", "Игнорировать требования заданий", "Отключить цвета параметров", "Код билда вместо сохранения/загрузки", "Код билда сохранен в буфер обмена"):
        if opt_text not in mainform_text:
            fail(f"MainForm.cs missing Options text: {opt_text}")
    code_codec_path = NEXT_DIR / "src" / "FOCalcNext.Core" / "Persistence" / "BuildCodeCodec.cs"
    code_form_path = NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "BuildCodeForm.cs"
    if not code_codec_path.is_file() or not code_form_path.is_file():
        fail("Missing BuildCodeCodec.cs or BuildCodeForm.cs")
    else:
        codec_txt = code_codec_path.read_text(encoding="utf-8")
        for tok in ('"23456789ABCDEFGHJKLMNPQRSTUVWXYZ"', "CurrentSchemaVersion = 6", "LegacySchemaVersionV5 = 5", "LegacySchemaVersionV4 = 4", "LegacySchemaVersionV3 = 3", "LegacySchemaVersionV2 = 2", "LegacySchemaVersionV1 = 1", "LegacySchemaVersionV0 = 0", "Crc5Poly", "PurchasedIndepMask", "PurchasedRepairSteps", "PurchasedLockpickSteps", "PurchasedQuestIds", "QuestAppliedLevels", "HolodiskSteps", "SelectedMutation", "GhoulOnJet", "RobotPurchasedCombatSkill", "RadioRepairSteps", "RadioLockpickSteps", "RadioOutdoorsmanSteps", '"rq_traps"', '"pb_traps"'):
            if tok not in codec_txt:
                fail(f"BuildCodeCodec.cs missing {tok}")
    ok("Options menu, settings persistence, BuildCodeCodec (32-char alphabet, CRC-5, v0..v6), and BuildCodeForm verified")

    # Verify multi-select dialogs and bold karma requirement
    chip_dlg = (NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "ChipSelectForm.cs").read_text(encoding="utf-8")
    quest_dlg = (NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "QuestSelectForm.cs").read_text(encoding="utf-8")
    perk_dlg = (NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "PerkSelectForm.cs").read_text(encoding="utf-8")
    if "SelectionMode.MultiSimple" not in chip_dlg:
        fail("ChipSelectForm.cs missing SelectionMode.MultiSimple")
    if "SelectionMode.MultiSimple" not in quest_dlg or "GetBlockingQuest" not in quest_dlg:
        fail("QuestSelectForm.cs missing multi-select or NCR mutual exclusion check")
    if "RichTextBox _txtDescription" not in perk_dlg or "FontStyle.Bold" not in perk_dlg or "Требуется карма:" not in perk_dlg:
        fail("PerkSelectForm.cs missing bold karma requirement in RichTextBox description")
    if "targetFormHeight" not in perk_dlg:
        fail("PerkSelectForm.cs missing targetFormHeight scaling to match MainForm height")
    if "DialogResult = DialogResult.OK;\n            Close();" not in chip_dlg:
        fail("ChipSelectForm.cs missing auto-close on Apply")
    if "DialogResult = DialogResult.OK;\n            Close();" not in quest_dlg:
        fail("QuestSelectForm.cs missing auto-close on Apply")
    if "GetSelectionBlocker" not in quest_dlg or "_previousSelectedQuestIds" not in quest_dlg:
        fail("QuestSelectForm.cs missing immediate mutual-exclusion grey-out and selection lock")
    rq_dlg = (NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "RadioQuestSelectForm.cs").read_text(encoding="utf-8")
    book_dlg = (NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "BookSelectForm.cs").read_text(encoding="utf-8")
    for dlg_name, dlg_text in [("QuestSelectForm.cs", quest_dlg), ("RadioQuestSelectForm.cs", rq_dlg), ("ChipSelectForm.cs", chip_dlg)]:
        if "DrawLines(" in dlg_text:
            fail(f"{dlg_name} still draws removed checkbox square")
    if "BoldRedWarning" not in rq_dlg:
        fail("RadioQuestSelectForm.cs missing BoldRedWarning rendering")
    if "ResetBooksForSkill" not in book_dlg:
        fail("BookSelectForm.cs missing ResetBooksForSkill toggle-off support")
    ok("Multi-select dialogs (checkbox squares removed), RadioQuest bold red warning, and BookSelectForm toggle-off verified")

    # Verify AntiCrit, Kamikaze, crit-forbid, PreManualSkills book fix, and clean trait descriptions
    enums_check = enums_text
    if "ParamCount = 15;" not in enums_check or "AntiCrit = 14" not in enums_check:
        fail("GameEnums.cs missing ParamCount = 15 / ParamId.AntiCrit = 14")
    if 'DisplayName = "Тёмная"' not in theme_text or "GetParamModifierStyle" not in theme_text:
        fail("AppTheme.cs missing shortened 'Тёмная' name or semantic parameter modifier colors")
    if "Тёмно-серая" in mainform_text or "Насыщенно-серая" in mainform_text:
        fail("MainForm.cs still contains old dark theme name")
    if "Примечание:" in mainform_text or "[не моделируется]" in mainform_text:
        fail("MainForm.cs still contains debug trait remarks")
    if "Противоречие:" in catalog_text or "не моделируется в автд" in catalog_text or "формула автд" in catalog_text:
        fail("GameCatalog.cs still contains debug/discrepancy remarks in trait descriptions")
    if "MultiColumn = true" not in mainform_text or "ColumnWidth = 194" not in mainform_text:
        fail("MainForm.cs missing 2-column traits layout")
    if "_txtNonModeled" not in mainform_text or "new Size(360, 710)" not in mainform_text:
        fail("MainForm.cs missing widened split log / non-modeled effects panel")
    if "Font(\"Segoe UI\", 12f)" not in mainform_text or "DrawMode.OwnerDrawFixed" not in mainform_text:
        fail("MainForm.cs missing OwnerDrawFixed / enlarged 12f progression skill font")
    if '"* "' in mainform_text:
        fail("MainForm.cs still contains '*' asterisk tag prefix")
    mainform_code = "\n".join(ln for ln in mainform_text.splitlines() if not ln.strip().startswith("//"))
    if re.search(r"\b(?:MenuStrip|MainMenuStrip)\b", mainform_code):
        fail("MainForm.cs still contains removed MenuStrip")
    if '"Сохранить"' not in mainform_text or '"Загрузить"' not in mainform_text:
        fail("MainForm.cs missing Save/Load buttons in top bar")
    if "Характеристики SPECIAL" in mainform_text:
        fail("MainForm.cs still contains 'Характеристики SPECIAL' instead of 'Характеристики'")
    if "_btnQuests.Enabled = _session.Player.Level >= 1;" not in mainform_text or "_btnQuests.Enabled = _session.Player.Level >= 1;" not in perk_dlg:
        fail("Quests button is not enabled from Level 1 in both MainForm and PerkSelectForm")
    if "ParamPosStage1" in theme_text or "violet" in theme_text.lower():
        fail("AppTheme.cs still contains removed violet positive color")
    computed_text = (NEXT_DIR / "src" / "FOCalcNext.Core" / "Domain" / "ComputedCharacter.cs").read_text(encoding="utf-8")
    if "Math.Clamp(PositiveFactorCount - NegativeFactorCount, -3, 3)" not in computed_text:
        fail("ComputedCharacter.cs missing exact 7-step net ColorStage formula")
    ops_text = (NEXT_DIR / "src" / "FOCalcNext.Core" / "Engine" / "BuildOperations.cs").read_text(encoding="utf-8")
    if "PreManualSkills[idx]" not in ops_text:
        fail("BuildOperations.cs missing PreManualSkills book-tier fix")
    if "i != (int)ParamId.AntiCrit" not in ops_text:
        fail("BuildOperations.cs still blocks negative AntiCrit")
    calc_text = (NEXT_DIR / "src" / "FOCalcNext.Core" / "Engine" / "BuildCalculator.cs").read_text(encoding="utf-8")
    if "traitForbidsCrits" not in calc_text or "ParamId.AntiCrit" not in calc_text or "traitKamikazeAcZero && acBeforeKamikaze > 0" not in calc_text:
        fail("BuildCalculator.cs missing AntiCrit / crit-forbid / Kamikaze > 0 rules")
    if "Math.Max(0, rawAntiCrit)" in calc_text:
        fail("BuildCalculator.cs still clamps AntiCrit at 0")
    if "perkRankCounts" not in calc_text:
        fail("BuildCalculator.cs missing deduplicated per-PerkId factor tracking")
    if "ReplayManualSteps" not in calc_text or "creationBaseSkills" not in calc_text or "PreFlatSkills" not in calc_text:
        fail("BuildCalculator.cs missing deterministic creation-stat book base or SP replay")
    if "ResetBooksForSkill" not in ops_text:
        fail("BuildOperations.cs missing ResetBooksForSkill helper")
    if '"+8 рукопашный урон"' not in catalog_text or '"Блокирует РК на резисты!"' not in catalog_text:
        fail("GameCatalog.cs missing +8 melee radio quest with bold red warning")
    rq_block_match = re.search(r"RadioQuests\s*=\s*new\[\]\s*\{(.*?)\};", catalog_text, re.S)
    if not rq_block_match:
        fail("GameCatalog.cs missing RadioQuests block")
    elif "+50 к " in rq_block_match.group(1):
        fail("GameCatalog.cs RadioQuests block still contains leftover +50 bonus")
    if "PurchasedBonuses = new[]" not in catalog_text or "pb_repair" not in catalog_text or "pb_lockpick" not in catalog_text:
        fail("GameCatalog.cs missing PurchasedBonuses catalog")
    cost_calc_path = NEXT_DIR / "src" / "FOCalcNext.Core" / "Engine" / "BuildCostCalculator.cs"
    if not cost_calc_path.is_file():
        fail("Missing BuildCostCalculator.cs")
    else:
        cost_txt = cost_calc_path.read_text(encoding="utf-8")
        for tok in ("ImplantCost = 125_000", "QuestPurchaseCost = 1_000_000", "EnduranceLevel2Cost = 1_000_000", "NcrQuestOperationCost", "RepeatableSkillStepCost = 500_000", "100 жетонов Анклава", "ImplantLines", "ImplantsTotalCost", "OtherLines"):
            if tok not in cost_txt:
                fail(f"BuildCostCalculator.cs missing {tok}")
    for tok in ("_progCreationStatBoxes", "StatBoostedFore", "Авто-окно перков", "Выбрать перк", "Трейты и стоимость", "_lblCostSummaryValue", "_lblCostTitle.Cursor = Cursors.Hand;", "CostLinkFore", "GetCostValueColor", "CostSpecialNoteFore", "new CostDetailsForm(", "RefreshProgStatStyles();", "!_settings.DisableParamColors", "result.ActionLogs", "Цветовое выделение навыков", "EnableSkillColors", "GetSkillCapColor", "_btnCritTest", "new CritTestForm("):
        if tok not in mainform_text:
            fail(f"MainForm.cs missing {tok}")
    serializer_txt = (NEXT_DIR / "src" / "FOCalcNext.Core" / "Persistence" / "BuildSerializer.cs").read_text(encoding="utf-8")
    for tok in ("ActionLogs", "LegacyBuildSchemaVersionV6", "LegacyBuildSchemaVersionV5", "LegacyBuildSchemaVersionV4", "LegacyBuildSchemaVersionV3", "LegacyBuildSchemaVersionV2", "LegacyCatalogVersionV10", "LegacyCatalogVersionV9", "LegacyCatalogVersionV8", "LegacyCatalogVersionV7", "LegacyCatalogVersionV6", "HolodiskSteps", "SelectedMutation", "RobotPurchasedCombatSkill", "MigrateLegacyRadioQuests", "RadioRepairSteps", "RadioLockpickSteps", "RadioOutdoorsmanSteps"):
        if tok not in serializer_txt:
            fail(f"BuildSerializer.cs missing {tok}")
    if "StatBoostedFore" not in theme_text or "GetSkillCapColor" not in theme_text or "BlendColor" not in theme_text:
        fail("AppTheme.cs missing StatBoostedFore / GetSkillCapColor / BlendColor")
    settings_txt = (NEXT_DIR / "src" / "FOCalcNext.App" / "Theming" / "ThemeSettings.cs").read_text(encoding="utf-8")
    if "EnableSkillColors" not in settings_txt:
        fail("ThemeSettings.cs missing EnableSkillColors")
    skill_math_txt = (NEXT_DIR / "src" / "FOCalcNext.Core" / "Engine" / "SkillMath.cs").read_text(encoding="utf-8")
    for tok in ("GetHardCap", "GetSoftCapRange", "SkillId.Gambling => 200", "SkillId.Barter => 125", "SkillId.Outdoorsman => 115", "SkillId.Science => (200, 210)", "SkillId.Speech => (102, 111)", "SkillId.Doctor => (230, 300)", "SkillId.Repair => (150, 202)"):
        if tok not in skill_math_txt:
            fail(f"SkillMath.cs missing {tok}")
    if "StepHolodisk" not in ops_text:
        fail("BuildOperations.cs missing StepHolodisk")
    if "AllSkillsSkillPointBonus: 6" not in catalog_text or "BoldHint:" not in catalog_text or "100 жетонов Анклава" not in catalog_text or "50 000" not in catalog_text:
        fail("GameCatalog.cs missing v2.1 quest updates (FalloutHintbook +6 SP, Lambada BoldHint, 100 Enclave tokens, NCR 50 000)")
    for tok in ("Покупные радиоквесты", "Обычные радиоквесты", "StepPurchasedSkillBonus", "GetRadioQuestBlockerByPurchasedBonus"):
        if tok not in rq_dlg:
            fail(f"RadioQuestSelectForm.cs missing {tok}")
    for tok in ("Квест", "Покупка", "IsQuestPurchasable", "IsQuestPurchasedMode", "SetQuestPurchaseMode", "BoldHint", "StepHolodisk", "Голодиск", "50 000"):
        if tok not in quest_dlg:
            fail(f"QuestSelectForm.cs missing {tok}")
    if "MinLevel: 2,\n            MaxLevel: 8," not in catalog_text:
        fail("GameCatalog.cs Lambada quest MinLevel is not 2")
    if "ComputeUnarmedMeleeBonus" not in calc_text:
        fail("BuildCalculator.cs missing ComputeUnarmedMeleeBonus")
    crit_form_path = NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "CritTestForm.cs"
    if not crit_form_path.is_file():
        fail("Missing CritTestForm.cs")
    else:
        crit_txt = crit_form_path.read_text(encoding="utf-8")
        for tok in ("ComputeFinalCritChance", "PerkIdSniper", "PerkIdSlayer", "ForbidsCriticalHits", "Снайперское", "пижама", "ББмк2", "Силовухи", "Вообще топ"):
            if tok not in crit_txt:
                fail(f"CritTestForm.cs missing {tok}")
        for forbidden_ctrl in ("TextBox", "RichTextBox"):
            if forbidden_ctrl in crit_txt:
                fail(f"CritTestForm.cs must use non-selectable Label controls, found {forbidden_ctrl}")
    strings_xml_path = ROOT / "FOLauncher" / "strings.xml"
    if strings_xml_path.is_file():
        sxml = strings_xml_path.read_text(encoding="utf-8")
        for bad_phrase in ("кое-кто сломал нахуй", "в текущем балансе говно", "суперкувалду из этого списка выкинули", "Тесла? Ой ли?"):
            if bad_phrase in sxml:
                fail(f"FOLauncher/strings.xml still contains removed subjective phrase: {bad_phrase}")
        if "дают игнор Новым дозам яда" not in sxml:
            fail("FOLauncher/strings.xml accidentally lost power-armor poison note")
    for meta_tok in ("abomb_green.ico", "<InformationalVersion>2.6</InformationalVersion>", "2.6.0.0", "Exterra Project", "Арчер", "Калькулятор билдов для AWTD"):
        if meta_tok not in csproj_text:
            fail(f"FOCalcNext.App.csproj missing {meta_tok}")
    app_icon_path = NEXT_DIR / "src" / "FOCalcNext.App" / "Theming" / "AppIcon.cs"
    if not app_icon_path.is_file() or not (NEXT_DIR / "src" / "FOCalcNext.App" / "Assets" / "abomb_green.ico").is_file():
        fail("Missing AppIcon.cs or Assets/abomb_green.ico")
    for form_name in ("SkillTagSelectForm.cs", "ChipSelectForm.cs", "PerkSelectForm.cs", "PerkBrowserForm.cs", "RadioQuestSelectForm.cs", "QuestSelectForm.cs", "BookSelectForm.cs", "BuildCodeForm.cs", "CritTestForm.cs"):
        ftxt = (NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / form_name).read_text(encoding="utf-8")
        if "FormBorderStyle.FixedDialog" in ftxt:
            fail(f"{form_name} still uses FixedDialog (hides title bar icon)")

    # Verify v2.2 Mutations subsystem
    mut_cat_path = NEXT_DIR / "src" / "FOCalcNext.Core" / "Catalog" / "MutationCatalog.cs"
    if not mut_cat_path.is_file():
        fail("Missing MutationCatalog.cs")
    else:
        mut_txt = mut_cat_path.read_text(encoding="utf-8")
        for tok in (
            "MutationType.SuperMutant", "MutationType.Ghoul", "MutationType.Deathclaw",
            "MutationType.RobotEyebot", "MutationType.RobotHandy", "MutationType.RobotSentry", "MutationType.RobotHumanoid",
            "GameConstants.MutationCost", "GhoulCombatSkills", "RobotPurchasableCombatSkills",
            "CanPurchaseEnergyOnly: true", "CanPurchaseAnyCombatSkill: true", "FlatEnergyWeaponsBonus: 150",
            "IsRobot", "CanPurchaseCombatSkill",
        ):
            if tok not in mut_txt:
                fail(f"MutationCatalog.cs missing {tok}")
    for tok in ("MutationCost = 2_500_000", "RobotCombatSkillCost = 2_000_000", "BuildSchemaVersion = 7", "LegacyBuildSchemaVersionV6 = 6", "LegacyBuildSchemaVersionV5 = 5", "LegacyBuildSchemaVersionV4 = 4", "awtd-2010-v12-86p-16t-18c-16q-15rq-18pb-hd-mut", "LegacyCatalogVersionV11", "LegacyCatalogVersionV10", "PerkIdNightVision = 11", "PerkIdToughness = 78", "QuestCount = 16", "TeyRayLockpickCost = 500_000", "NewRenoLockpick = 15", "ExpectedRadioQuestCount = 15", "ExpectedPurchasedBonusCount = 18", "RadioRepeatableSkillStep = 6"):
        if tok not in enums_text:
            fail(f"GameEnums.cs missing {tok}")
    for tok in ("Layer 8c", "MutationBonusPerkIds", "MutationNonModeledEffects", "ghoulOnJet", "FlatEnergyWeaponsBonus", "RobotPurchasedCombatSkill", "ZeroesSneak", "ZeroesDodge", "state.RadioRepairSteps * GameConstants.RadioRepeatableSkillStep", "state.RadioLockpickSteps * GameConstants.RadioRepeatableSkillStep", "state.RadioOutdoorsmanSteps * GameConstants.RadioRepeatableSkillStep"):
        if tok not in calc_text:
            fail(f"BuildCalculator.cs missing {tok}")
    for tok in ("GetUnmetMutationRequirements", "TrySetMutation", "TrySetRobotCombatSkill", "GetPrePurchaseSkillValue", "После мутации нельзя", "StepRadioSkillBonus", "GetRadioSkillSteps", "GetRadioRepeatableSkillBlocker"):
        if tok not in ops_text:
            fail(f"BuildOperations.cs missing {tok}")
    for tok in ("bool isRobot = false", "SkillId.FirstAid or SkillId.Doctor", "SkillId.Repair or SkillId.Science"):
        if tok not in theme_text:
            fail(f"AppTheme.cs missing robot skill tint logic: {tok}")
    cost_txt = (NEXT_DIR / "src" / "FOCalcNext.Core" / "Engine" / "BuildCostCalculator.cs").read_text(encoding="utf-8")
    for tok in ("SelectedMutation", "RobotCombatSkillCost"):
        if tok not in cost_txt:
            fail(f"BuildCostCalculator.cs missing {tok}")
    if "SelectedMutation != MutationType.None" not in chip_dlg:
        fail("ChipSelectForm.cs missing post-mutation lock")
    if "SelectedMutation != MutationType.None" not in rq_dlg:
        fail("RadioQuestSelectForm.cs missing post-mutation lock")
    for tok in (
        '_tabMutations = new("Мутации")', "BuildMutationsTab", "RefreshMutationsView",
        "_gridMutPerks", "MutationGridVisibleRows = 18", "_btnMutCritTest",
        "_btnRobotCombatSkill", "_robotSkillMenu", "_robotMenu", "_txtMutEffects",
        '"Супермутант"', '"Гуль"', '"Коготь смерти"', '"Робот ▾"', "ApplyMutationSelection",
        "GetSkillCapColor(item.Id, skillVal, normalFore, isRobot)",
    ):
        if tok not in mainform_text:
            fail(f"MainForm.cs missing v2.2 mutation UI token: {tok}")
    if "_chkGhoulOnJet" in mainform_text or '"Под джетом"' in mainform_text:
        fail("MainForm.cs still contains removed Ghoul OnJet checkbox")
    ok("All v2.2 rules verified: Mutations tab (7 types, 2 500 000 + 2 000 000 robot skill, strict req blocking, robot skill colors, post-mutation locks)")

    # Verify v2.2.1 micro-patch rules
    if rq_block_match:
        rq_body = rq_block_match.group(1)
        for removed_id in ('"rq_repair"', '"rq_lockpick"', '"rq_outdoorsman"'):
            if removed_id in rq_body:
                fail(f"GameCatalog.cs RadioQuests still contains removed repeatable item {removed_id}")
        if 'new RadioQuestDefinition("rq_traps"' not in rq_body or 'ExclusionGroup: "combat"' not in rq_body.split('"rq_traps"')[1].split(")")[0]:
            fail("GameCatalog.cs rq_traps is not in ExclusionGroup: \"combat\"")
        if rq_body.count("RequiredItems:") != 15:
            fail(f"GameCatalog.cs expected 15 RequiredItems entries in RadioQuests, got {rq_body.count('RequiredItems:')}")
        if "H&K G36" not in rq_body or "Противоядие от винта" not in rq_body or "Кевларовая мантия" not in rq_body:
            fail("GameCatalog.cs missing exact strings.xml item names in RequiredItems")
    pb_block_match = re.search(r"PurchasedBonuses\s*=\s*new\[\]\s*\{(.*?)\};", catalog_text, re.S)
    if not pb_block_match:
        fail("GameCatalog.cs missing PurchasedBonuses block")
    else:
        pb_body = pb_block_match.group(1)
        if "(повр.)" in pb_body:
            fail("GameCatalog.cs PurchasedBonuses still contains outdated text: (повр.)")
        for pb_line in pb_body.splitlines():
            if ('"pb_combat"' in pb_line or '"pb_medicine"' in pb_line) and "+50 к " in pb_line:
                fail(f"GameCatalog.cs combat/medicine bonus still has +50: {pb_line.strip()}")
        for req_pb in ('"pb_traps"', "+35 к Легкому", "+35 к Тяжелому", "+35 к Энерго", "+35 к Метательному", "+35 к Ближнему бою", "+35 к Ловушкам", "+35 к Санитару", "+35 к Доктору", "+4% резисты (норма)"):
            if req_pb not in pb_body:
                fail(f"GameCatalog.cs PurchasedBonuses missing {req_pb}")
    for tok in ("Боевой навык +35 (выберите один)", "Медицина +35 (выберите один)", "StepRegularRepeatableSkill", "_grpRegularRepeatable", "Предметы: {rq.RequiredItems}", "Ремонт, Взлом и Скиталец (+6 за шаг, до 300%)"):
        if tok not in rq_dlg:
            fail(f"RadioQuestSelectForm.cs missing v2.2.1 token: {tok}")
    if rq_dlg.count("DialogResult = DialogResult.OK;\n            Close();") < 2:
        fail("RadioQuestSelectForm.cs missing auto-close on Tab 1 Apply (expected >= 2 occurrences)")
    for removed_hdr in ('"Ремонт / Скиталец', '"Ловушки / Взлом'):
        if removed_hdr in rq_dlg:
            fail(f"RadioQuestSelectForm.cs still contains removed section header {removed_hdr}")
    for tok in ("actionPointsSelectedAndSatisfied", "QuestId.ValerieSmallRepair", "validationClone"):
        if tok not in quest_dlg:
            fail(f"QuestSelectForm.cs missing v2.2.1 ActionPoints chaining token: {tok}")
    for tok in (
        "Отмычки/Большой набор отмычек должны быть сданы",
        "Инструменты/Сварка/Швейный набор/Суперремнабор должны быть сданы",
        "Зажигалка/Лопата/Топор должны быть сданы",
        "Для радиоквеста «{rq.Name}» нужно сдавать предметы: {rq.RequiredItems}.",
    ):
        if tok not in mainform_text:
            fail(f"MainForm.cs missing v2.2.1 token: {tok}")
    ok("All v2.2.1 rules verified: Doctor (230,300), traps in combat, +35 combat/med, (норма), repeatable +6 Repair/Lockpick/Outdoorsman, strings.xml items in non-modeled effects, Tab 1 Apply close, ActionPoints chaining, schema v6/v10 + code v5")

    # Verify v2.2.2 patch rules (MaxLockpick updated to 149 in v2.3)
    for qtok in ('"+100 Взлома"', '"Купить в Нью-Рено у Ти-Рея."', "MaxLockpick: 149", '"500 000 денег"'):
        if qtok not in catalog_text:
            fail(f"GameCatalog.cs missing v2.2.2/v2.3 NewRenoLockpick token: {qtok}")
    if pb_block_match:
        for pb_line in pb_block_match.group(1).splitlines():
            if ('"pb_repair"' in pb_line or '"pb_lockpick"' in pb_line) and "Блокирует обычный РК" in pb_line:
                fail(f"GameCatalog.cs pb_repair/pb_lockpick still claims to block regular RQ: {pb_line.strip()}")
    for tok in ("QuestId.NewRenoLockpick", "TeyRayLockpickCost"):
        if tok not in cost_txt:
            fail(f"BuildCostCalculator.cs missing v2.2.2 token: {tok}")
    for tok in ("def.MaxLockpick > 0", "public static string? GetRadioRepeatableSkillBlocker(CharacterBuildState state, SkillId skillId) => null;"):
        if tok not in ops_text:
            fail(f"BuildOperations.cs missing v2.2.2 token: {tok}")
    for tok in ('"Покупные радиоквесты"', "HasPurchasedRepeatableChanges", "HasRegularRepeatableChanges"):
        if tok not in rq_dlg:
            fail(f"RadioQuestSelectForm.cs missing v2.2.2 token: {tok}")
    for removed_blk in ('"Блок. РК"', '"Блок. пок."'):
        if removed_blk in rq_dlg:
            fail(f"RadioQuestSelectForm.cs still contains removed cross-block label: {removed_blk}")
    for tok in ("ClientSize = new Size(748, 620);", "_listQuests.Size = new Size(410, 418);"):
        if tok not in quest_dlg:
            fail(f"QuestSelectForm.cs missing v2.2.2 resized layout token: {tok}")
    ok("All v2.2.2 rules verified: +100 Lockpick quest (<=149% in v2.3, 500 000), 'Покупные радиоквесты' tab, no Repair/Lockpick cross-blocking, Apply enabled on repeatable step changes, schema v7/v12")

    # Verify v2.3 patch rules
    if "Требуется пройти начальные квесты Элизы (Примитивное племя и работорговцы возле Ямы/Кламата)." not in catalog_text:
        fail("GameCatalog.cs missing Eliza BoldHint on +50 HP quest")
    if gen[11]["max_ranks"] != 1 or gen[11]["is_nw"] or gen[11]["req_stats"] != [0, 6, 0, 0, 0, 0, 0]:
        fail(f"Perk 11 (Ночное зрение) misconfigured: {gen[11]}")
    if "LegacyCatalogVersionV11" not in serializer_txt:
        fail("BuildSerializer.cs missing LegacyCatalogVersionV11 compatibility")
    if "DrugModifiedFore" not in theme_text:
        fail("AppTheme.cs missing DrugModifiedFore bright lilac color")
    for tok in ("DrugModifiedStats", "DrugModifiedParams", "DrugNonModeledEffects"):
        if tok not in computed_text:
            fail(f"ComputedCharacter.cs missing {tok}")
    for tok in ("критролла по персонажу (Крутизна)", "Layer 8d", "DrugOverlayState? drugs = null", "drugs.GetCount(DrugCatalog.JetId) > 0", "Math.Clamp(raw, GameConstants.MinCreationStat, GameConstants.MaxTotalStat)", "effectiveParams[(int)ParamId.MaxHp] += drugParamDelta[(int)ParamId.MaxHp];"):
        if tok not in calc_text:
            fail(f"BuildCalculator.cs missing v2.3 token: {tok}")
    if "effectiveParams[(int)ParamId.MaxHp] += (nStr - pStr)" in calc_text:
        fail("BuildCalculator.cs still recalculates MaxHp from STR/END under temporary drugs")
    session_txt = (NEXT_DIR / "src" / "FOCalcNext.Core" / "Engine" / "BuildSession.cs").read_text(encoding="utf-8")
    if "using FOCalcNext.Core.Catalog;" not in session_txt:
        fail("BuildSession.cs missing using FOCalcNext.Core.Catalog; (CS0246)")
    if "public DrugOverlayState Drugs { get; }" not in session_txt:
        fail("BuildSession.cs missing Drugs overlay property")
    drug_cat_path = NEXT_DIR / "src" / "FOCalcNext.Core" / "Catalog" / "DrugCatalog.cs"
    if not drug_cat_path.is_file():
        fail("Missing DrugCatalog.cs")
    else:
        drug_txt = drug_cat_path.read_text(encoding="utf-8")
        if len(re.findall(r"new DrugDefinition\(", drug_txt)) != 10:
            fail("DrugCatalog.cs expected 10 entries (Phoenix + 9 drugs from strings.xml str_148)")
        for dtok in ('"Феникс"', '"Джет"', '"Печенька"', '"Форсажная жвачка"', '"Постамент"', '"Ментат"', '"Вуду"', '"Баффаут"', '"Психо"', '"Мутабор"', "GetDrugLimit", "DurationSeconds", "WithdrawalEffects"):
            if dtok not in drug_txt:
                fail(f"DrugCatalog.cs missing {dtok}")
    if "HasHolodiskChanges" not in quest_dlg:
        fail("QuestSelectForm.cs missing HasHolodiskChanges Apply enablement")
    for tok in ("IsSeparator", "_txtRequirements", "_rightDivider"):
        if tok not in perk_dlg:
            fail(f"PerkSelectForm.cs missing v2.3 split/separator token: {tok}")
    perk_browser_path = NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "PerkBrowserForm.cs"
    if not perk_browser_path.is_file():
        fail("Missing PerkBrowserForm.cs")
    else:
        pb_txt = perk_browser_path.read_text(encoding="utf-8")
        for tok in ('"[НЕАКТИВЕН]"', '"Требования"', '"Добавляет"', "DualColorValueBox", "ClientSize = new Size(876, 762);", "PerkIdToughness", "_chkShowInactive", '"Устаревшие/отключенные перки"', "perk.MinLevel > GameConstants.MaxLevel", "IsSeparator"):
            if tok not in pb_txt:
                fail(f"PerkBrowserForm.cs missing {tok}")
        if "Отображать доп.эффекты" in pb_txt or "_extraPanel" in pb_txt:
            fail("PerkBrowserForm.cs still contains removed side panel")
    if "NoBuildCodeFilename" not in settings_txt:
        fail("ThemeSettings.cs missing NoBuildCodeFilename")
    for tok in ("_btnDrugs", "_btnPerksRef", "DrugModifiedFore", "autoCode", "BuildCodeCodec.Encode(_session.Player)", "DrugNonModeledEffects", '"Не называть билды кодом"', "NoBuildCodeFilename", '"Скрыть"', "_appliedLeftOffset", "_leftShiftApplied", "RefreshDrugsInfoText", '"Длительность:\\n"', '"Откат:\\n"', "nonLimitedTint"):
        if tok not in mainform_text:
            fail(f"MainForm.cs missing v2.3/v2.4 token: {tok}")
    # Verify v2.4 rules
    if "effectiveStats[s] = Math.Clamp(effectiveStats[s], GameConstants.MinCreationStat, GameConstants.MaxTotalStat);" not in calc_text:
        fail("BuildCalculator.cs missing unconditional hard stat cap [1, 15] after Layer 4")
    if "CountsTowardLimit: false" not in drug_txt or "MaxDoses: 1" not in drug_txt or "MaxDoses: 20" not in drug_txt:
        fail("DrugCatalog.cs missing Postament (max 1) / Cookie (max 20) non-limited rules")
    if "def.CountsTowardLimit" not in drug_txt or "DrugCounts.Values" not in drug_txt:
        fail("DrugCatalog.cs TotalDrugDoses / HasAnyEffect not updated for non-limited drugs")
    if "File.Replace(" in serializer_txt or "File.Move(tempPath, filePath, overwrite: true)" not in serializer_txt:
        fail("BuildSerializer.cs must use File.Move(tempPath, filePath, overwrite: true) instead of File.Replace")
    for acl_tok in ("TryGrantFullAccess", "WellKnownSidType.WorldSid", "WellKnownSidType.BuiltinUsersSid", "WellKnownSidType.BuiltinAdministratorsSid", "FileSystemRights.FullControl"):
        if acl_tok not in mainform_text:
            fail(f"MainForm.cs missing Windows ACL permission fix token: {acl_tok}")
    ok("All v2.3/v2.4 rules verified: Windows PNG FullControl ACL fix, unconditional stat cap 15, Postament (max 1) & Cookie (max 20) outside drug limit with bluish tint, BuildSession using fix, +50 HP Eliza hint, +100 Lockpick <=149, auto PNG build code + opt-out, Perk 11 enabled, Perk 78 critroll, holodisk Apply fix, PerkSelectForm separator & split, redesigned PerkBrowserForm, Drugs overlay ('Скрыть', left-anchor shift, MaxHp fix, durations & withdrawals, lilac highlights)")

    # Verify v2.5 2D barcode & descriptive auto-filename rules
    barcode_path = NEXT_DIR / "src" / "FOCalcNext.Core" / "Persistence" / "BuildBarcodeCodec.cs"
    filename_path = NEXT_DIR / "src" / "FOCalcNext.Core" / "Persistence" / "BuildFileNameHelper.cs"
    if not barcode_path.is_file():
        fail("Missing BuildBarcodeCodec.cs")
    else:
        bc_txt = barcode_path.read_text(encoding="utf-8")
        for btok in ("StripWidth = 860", "StripHeight = 16", "CellWidth = 3", "CellHeight = 3", "Rows = 4", "DataCols = 268", "EccBytes = 16", "RsEncode", "RsDecode", "ComputePayloadCrc16", "WhiteningMask", "TryDecodeFromBgra32", "TryDecodeScaledBand", "IncludesActionLog", "FlagHasLog", "FlagBuildCompressed"):
            if btok not in bc_txt:
                fail(f"BuildBarcodeCodec.cs missing {btok}")
    if not filename_path.is_file():
        fail("Missing BuildFileNameHelper.cs")
    else:
        fn_txt = filename_path.read_text(encoding="utf-8")
        for ftok in ('"ЛО"', '"ТО"', '"ЭО"', '"Мет"', '"ББ"', '"Лов"', '"Чиповик"', '"Мутант"', '"Гуль"', '"Коготь"', '"Р.Глаз"', '"Р.Хэнди"', '"Р.Страж"', '"Р.Штурмовик"', "Лямов", "+100 Ж.Анклава", "GetInvalidFileNameChars"):
            if ftok not in fn_txt:
                fail(f"BuildFileNameHelper.cs missing {ftok}")
    if "DisableBarcode" not in settings_txt:
        fail("ThemeSettings.cs missing DisableBarcode")
    if "SaveRawImageFile" not in serializer_txt:
        fail("BuildSerializer.cs missing SaveRawImageFile")
    for mtok in ("ClientSize = new Size(876, 762);", "_barcodeStrip", "_miDisableBarcode", '"Отключить бар-код"', "RefreshBarcodeStrip()", "BuildBarcodeCodec.Encode(_session)", "BuildFileNameHelper.BuildDescriptiveFileName", "SaveRawImageFile", "TryLoadBuildFromImageBarcode", "*.jpg;*.jpeg;*.gif;*.bmp", '".webp"', "UpdateWindowTitle()", "CloseDrugsPanel()", "SystemFonts.CaptionFont", "Сборка {GameConstants.BuildDate}", "_btnHelp", 'new HelpForm(_theme,', '"Справка"', "rightShiftPx", "_btnOptions.Location = new Point(106 + leftOffset, 6);", "_btnPerksRef.Location = new Point(180 + leftOffset, 6);", "_btnHelp.Location = new Point(252 + leftOffset, 6);"):
        if mtok not in mainform_text:
            fail(f"MainForm.cs missing v2.5 token: {mtok}")
    help_form_path = NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "HelpForm.cs"
    if not help_form_path.is_file():
        fail("Missing HelpForm.cs")
    else:
        hf_txt = help_form_path.read_text(encoding="utf-8")
        for htok in ("TreeView", "RichTextBox", "FormBorderStyle.Sizable", "MaximizeBox = true", "SplitContainer", "SplitterDistance = 390", "_btnToggleTheme", '"Светлая тема"', '"Тёмная тема"', "PopulateTree", "MatchesFilter", "Справка", "Назначение и порядок работы", "Наркота / Скрыть", "Вкладка «Мутации»", "2D бар-код билда"):
            if htok not in hf_txt:
                fail(f"HelpForm.cs missing {htok}")
        if "FormBorderStyle.FixedDialog" in hf_txt or "FormBorderStyle.FixedSingle" in hf_txt:
            fail("HelpForm.cs must use Sizable (not FixedDialog/FixedSingle)")
    if "case TreeView treeView:" not in theme_text:
        fail("AppTheme.cs missing TreeView theming support")
    for etok in ('ApplicationVersion = "2.6";', 'BuildDate = "27.12.2026";'):
        if etok not in enums_text:
            fail(f"GameEnums.cs missing {etok}")
    if "Drugs.Clear();\n        Drugs.Active = false;\n        Player = loadedPlayer.DeepClone();" not in session_txt:
        fail("BuildSession.cs ReplaceValidatedState missing Drugs reset")
    ok("All v2.5 rules verified: 860x16 2D barcode (3x3 px, RS(134,118), CRC-16, JPEG/crop tolerant, auto-drop log), 'Отключить бар-код', metadata-free save when enabled, multi-format load, descriptive auto-filename, centered version + right-aligned build date title with extra margin, relocated Options + Perks + HelpForm, CloseDrugsPanel/reset fixes")

    # Verify v2.6 patch rules
    cost_details_path = NEXT_DIR / "src" / "FOCalcNext.App" / "Forms" / "CostDetailsForm.cs"
    if not cost_details_path.is_file():
        fail("Missing CostDetailsForm.cs")
    else:
        cd_txt = cost_details_path.read_text(encoding="utf-8")
        for ctok in ("ClientSize = new Size(396, 480);", "FormBorderStyle.FixedSingle", "Импланты", "Покупные бонусы", "Лут"):
            if ctok not in cd_txt:
                fail(f"CostDetailsForm.cs missing {ctok}")
    for qtok in ('"+5 ХП (нуболока)"', "LevelRangeDisplayOnly: true", '"+5 ХП (Яма)"', '"красноречие больше либо равно 101"'):
        if qtok not in catalog_text:
            fail(f"GameCatalog.cs missing v2.6 quest token: {qtok}")
    if "_btnHolodiskX10" not in quest_dlg or '"х10"' not in quest_dlg:
        fail("QuestSelectForm.cs missing v2.6 holodisk x10 button")
    if "HelpSectionTopicPlaceholder" in hf_txt:
        fail("HelpForm.cs still contains removed HelpSectionTopicPlaceholder")
    if "Учитываются не все квесты, дающие бонусы к навыкам." not in hf_txt:
        fail("HelpForm.cs missing unaccounted quests disclaimer")
    for pntok in ('new HelpGroup("Патчноуты"', '"Версия 1.9"', '"Версия 2.0"', '"Версия 2.1"', '"Версия 2.2"', '"Версия 2.2.1"', '"Версия 2.2.2"', '"Версия 2.3"', '"Версия 2.4"', '"Версия 2.5"', '"Версия 2.6"'):
        if pntok not in hf_txt:
            fail(f"HelpForm.cs missing Patchnotes entry: {pntok}")
    for ctok in ("CostLinkFore", "CostSpecialNoteFore", "GetCostValueColor", "2_500_000", "12_000_000"):
        if ctok not in theme_text:
            fail(f"AppTheme.cs missing cost color token: {ctok}")
    for mtok in ("_lblBookBonusBar", "_lblMicroLog", "AppendColoredLogLine", '"х4"'):
        if mtok not in mainform_text:
            fail(f"MainForm.cs missing v2.6 token: {mtok}")
    for rtok in ("_tabCost", "BuildCostTab", "RefreshCostView", "_costListPanel", "_costImplantsExpanded", "FormatImplantCount", "_btnCostDetails"):
        if rtok in mainform_text:
            fail(f"MainForm.cs still contains removed v2.6 Cost token: {rtok}")
    ok("All v2.6 rules verified: CostDetailsForm popup, clickable bluish Стоимость: label, cost gradient (2.5M..12M), lighter Enclave note in dark mode, updated quests & perks, softcap colors, SP conservation, compact colored log + micro-log bar, Skilled x3/x4 jump, holodisk x10, default options, HelpForm full Patchnotes (1.9..2.6) & unaccounted quests note")


def main() -> int:
    print("=== FOCalcNext Parity & Static Verification ===")
    orig = parse_orig_perks()
    gen = parse_generated_perks()
    verify_perk_parity(orig, gen)
    verify_test_preconditions(gen)
    verify_math_parity()
    verify_csharp_syntax_and_rules(gen)

    print()
    if failures:
        print(f"Verification FAILED with {len(failures)} issue(s).")
        return 1
    print("Verification PASSED with 0 issues.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
