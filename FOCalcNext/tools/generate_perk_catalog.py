#!/usr/bin/env python3
"""Extracts all 86 perk definitions verbatim from FoCalc/FoCalc/FOnlineCalc/Objects/Perks.cs
into FOCalcNext/src/FOCalcNext.Core/Catalog/PerkCatalog.cs with 14-element param arrays."""

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "FoCalc" / "FoCalc" / "FOnlineCalc" / "Objects" / "Perks.cs"
DST = ROOT / "FOCalcNext" / "src" / "FOCalcNext.Core" / "Catalog" / "PerkCatalog.cs"

def cs_str(s: str) -> str:
    return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'

def main() -> None:
    text = SRC.read_text(encoding="utf-8")
    perks = {
        i: {
            "id": i,
            "name": "",
            "text": "",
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
        field = "name" if m.group(2) == "Name" else "text"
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
                raise ValueError(f"Unexpected {method} args on perk {idx}: {args}")
            args = args[:14]
        elif len(args) != expected_len:
            raise ValueError(f"Unexpected {method} len on perk {idx}: {len(args)} != {expected_len}")
        perks[idx][field] = args

    lines = [
        "using FOCalcNext.Core.Domain;",
        "",
        "namespace FOCalcNext.Core.Catalog;",
        "",
        "/// <summary>",
        "/// Exact immutable catalog of all 86 perks extracted from FoCalc/FoCalc/FOnlineCalc/Objects/Perks.cs.",
        "/// Param arrays are normalized to 14 elements (the unused 15th argument in the original source was always 0).",
        "/// </summary>",
        "public static class PerkCatalog",
        "{",
        "    public static readonly IReadOnlyList<PerkDefinition> All = new[]",
        "    {",
    ]

    for i in range(86):
        p = perks[i]
        if not p["name"]:
            raise ValueError(f"Missing name for perk {i}")
        excl = []
        if i == 42:
            excl = [61]
        elif i == 61:
            excl = [42]
        req_karma = 50 if i == 29 else 0
        is_han = "true" if i == 44 else "false"
        is_tag = "true" if i == 77 else "false"
        is_bw = "true" if i == 82 else "false"
        is_nw = "true" if "не работает" in p["text"].lower() else "false"

        def fmt_arr(arr):
            return "new[] { " + ", ".join(str(x) for x in arr) + " }"

        lines.append("        new PerkDefinition(")
        lines.append(f"            Id: {i},")
        lines.append(f"            Name: {cs_str(p['name'])},")
        lines.append(f"            Description: {cs_str(p['text'])},")
        lines.append(f"            MinLevel: {p['min_level']},")
        lines.append(f"            MaxRanks: {p['max_ranks']},")
        lines.append(f"            RequiredStats: {fmt_arr(p['req_stats'])},")
        lines.append(f"            RequiredParams: {fmt_arr(p['req_params'])},")
        lines.append(f"            RequiredSkills: {fmt_arr(p['req_skills'])},")
        lines.append(f"            StatBonuses: {fmt_arr(p['add_stats'])},")
        lines.append(f"            ParamBonuses: {fmt_arr(p['add_params'])},")
        lines.append(f"            SkillPointBonuses: {fmt_arr(p['add_skills'])},")
        lines.append(f"            MutuallyExclusivePerkIds: " + (fmt_arr(excl) if excl else "Array.Empty<int>()") + ",")
        lines.append(f"            RequiredKarma: {req_karma},")
        lines.append(f"            IsHereAndNow: {is_han},")
        lines.append(f"            IsExtraTag: {is_tag},")
        lines.append(f"            IsBookworm: {is_bw},")
        lines.append(f"            IsNotWorking: {is_nw})" + ("," if i < 85 else ""))

    lines += [
        "    };",
        "",
        "    private static readonly Dictionary<int, PerkDefinition> Map = All.ToDictionary(p => p.Id);",
        "",
        "    public static PerkDefinition GetById(int id)",
        "    {",
        "        if (!Map.TryGetValue(id, out var perk))",
        "            throw new KeyNotFoundException($\"Перк с ID {id} не найден в каталоге.\");",
        "        return perk;",
        "    }",
        "",
        "    public static bool TryGetById(int id, out PerkDefinition? perk) => Map.TryGetValue(id, out perk);",
        "",
        "    public static void ValidateCatalog()",
        "    {",
        "        if (All.Count != GameConstants.ExpectedPerkCount)",
        "            throw new InvalidOperationException($\"Ожидалось {GameConstants.ExpectedPerkCount} перков, найдено {All.Count}.\");",
        "        for (int i = 0; i < All.Count; i++)",
        "        {",
        "            var p = All[i];",
        "            if (p.Id != i)",
        "                throw new InvalidOperationException($\"Нарушен порядок ID перков на позиции {i}: {p.Id}.\");",
        "            if (p.RequiredStats.Length != GameConstants.StatCount || p.StatBonuses.Length != GameConstants.StatCount)",
        "                throw new InvalidOperationException($\"Неверная длина массива SPECIAL для перка {p.Id}.\");",
        "            if (p.RequiredParams.Length != GameConstants.LegacyPerkParamCount || p.ParamBonuses.Length != GameConstants.LegacyPerkParamCount)",
        "                throw new InvalidOperationException($\"Неверная длина массива параметров для перка {p.Id}.\");",
        "            if (p.RequiredSkills.Length != GameConstants.SkillCount || p.SkillPointBonuses.Length != GameConstants.SkillCount)",
        "                throw new InvalidOperationException($\"Неверная длина массива навыков для перка {p.Id}.\");",
        "        }",
        "    }",
        "}",
        "",
    ]

    DST.parent.mkdir(parents=True, exist_ok=True)
    DST.write_text("\n".join(lines), encoding="utf-8")
    print(f"Generated {DST} with {len(perks)} perks.")

if __name__ == "__main__":
    main()
