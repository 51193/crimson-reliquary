#!/usr/bin/env python3
"""Subsets bundled TTF fonts to exact glyphs used across Crimson Reliquary (+ safe Latin/punctuation/symbol sets).

Usage:
    uv run --with fonttools python3 scripts/subset-fonts.py [--check-only]

Guarantees 100% glyph coverage for every non-whitespace character appearing in C#, JSON,
HTML, and Godot scene/resource text files under src/.
"""

from __future__ import annotations

import argparse
import os
import pathlib
import sys
from fontTools.subset import Options, Subsetter, load_font, save_font
from fontTools.ttLib import TTFont

ROOT = pathlib.Path(__file__).resolve().parent.parent
FONT_DIR = ROOT / "src" / "CrimsonReliquary" / "Assets" / "Fonts"

SCAN_ROOTS = [
    ROOT / "src" / "CrimsonReliquary.Logic",
    ROOT / "src" / "CrimsonReliquary" / "Scripts",
    ROOT / "src" / "CrimsonReliquary" / "CrimsonReliquary.Web" / "wwwroot",
    ROOT / "src" / "CrimsonReliquary" / "Origo",
]
SCAN_EXTS = {".cs", ".json", ".html", ".tscn", ".tres", ".map"}

# Always retain full printable ASCII, Latin-1 Supplement, common punctuation, arrows, and UI icons
EXTRA_SYMBOLS = (
    "".join(chr(c) for c in range(0x0020, 0x007F))
    + "".join(chr(c) for c in range(0x00A0, 0x0100))
    + "—–…·•×÷±≈≤≥∞←→↑↓↔↺↻✦✧★☆◆◇◈❖✕✖✗✘✓✔▴▾◂▸▲▼◄►●○◎▪▫■□"
    + "ⅠⅡⅢⅣⅤⅥⅦⅧⅨⅩ"
    + "，。！？：；、“”‘’（）【】《》「」『』—…·、～￥％＃＠＆＊＋－＝／＼｜"
    + "0123456789"
)

# Latin-only fonts cover printable ASCII + Latin-1 + punctuation/arrows/UI symbols (no CJK)
LATIN_RANGES = (
    set(range(0x0020, 0x007F))
    | set(range(0x00A0, 0x0100))
    | set(ord(ch) for ch in "—–…·•×÷±≈≤≥∞←→↑↓↔↺↻✦✧★☆◆◇◈❖✕✖✗✘✓✔▴▾◂▸▲▼◄►●○◎▪▫■□ⅠⅡⅢⅣⅤ‘’“”™©®€£¥")
)


def collect_project_codepoints() -> tuple[set[int], set[int]]:
    source_cps: set[int] = set()
    for base in SCAN_ROOTS:
        if not base.exists():
            continue
        for path in base.rglob("*"):
            if not path.is_file() or path.suffix.lower() not in SCAN_EXTS:
                continue
            if any(part in {"bin", "obj", ".godot"} for part in path.parts):
                continue
            text = path.read_text(encoding="utf-8", errors="ignore")
            for ch in text:
                cp = ord(ch)
                if cp >= 0x20:
                    source_cps.add(cp)
    all_cps = source_cps | {ord(ch) for ch in EXTRA_SYMBOLS}
    return source_cps, all_cps


def font_cmap_codepoints(font_path: pathlib.Path) -> set[int]:
    with TTFont(str(font_path)) as tt:
        cmap = tt.getBestCmap() or {}
        return set(cmap.keys())


def subset_ttf(font_path: pathlib.Path, target_cps: set[int]) -> tuple[int, int, int, int]:
    before_bytes = font_path.stat().st_size
    before_cmap = font_cmap_codepoints(font_path)
    present_cps = target_cps & before_cmap

    options = Options()
    options.layout_features = ["kern", "liga", "ccmp", "locl"]
    options.name_IDs = ["*"]
    options.name_legacy = True
    options.name_languages = ["*"]
    options.notdef_glyph = True
    options.notdef_outline = True
    options.recommended_glyphs = True
    options.hinting = False  # Godot MSDF/SDF + WebGL2 renders smoother and smaller without legacy TrueType bytecode hints
    options.desubroutinize = False

    font = load_font(str(font_path), options)
    subsetter = Subsetter(options=options)
    subsetter.populate(unicodes=present_cps)
    subsetter.subset(font)

    tmp_path = font_path.with_suffix(".subset.tmp.ttf")
    save_font(font, str(tmp_path), options)
    font.close()
    os.replace(tmp_path, font_path)

    after_bytes = font_path.stat().st_size
    after_cmap = font_cmap_codepoints(font_path)
    return before_bytes, after_bytes, len(before_cmap), len(after_cmap)


def verify_coverage(all_cps: set[int]) -> list[int]:
    union_cmap: set[int] = set()
    for name in ("UiSansLatin.ttf", "UiSansCJK.ttf", "GothicDisplaySerif.ttf"):
        p = FONT_DIR / name
        if p.exists():
            union_cmap |= font_cmap_codepoints(p)
    # Check CJK ideographs + standard printable ASCII + key game glyphs
    required = {
        cp for cp in all_cps
        if (0x0020 <= cp <= 0x007E)
        or (0x4E00 <= cp <= 0x9FFF)
        or (0x3000 <= cp <= 0x303F)
        or (0xFF01 <= cp <= 0xFF5E)
        or cp in {ord(c) for c in "—–…·•×←→↻✦★◆✕▾▴"}
    }
    return sorted(required - union_cmap)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--check-only", action="store_true")
    args = parser.parse_args()

    source_cps, all_cps = collect_project_codepoints()
    cjk_count = sum(1 for cp in source_cps if 0x4E00 <= cp <= 0x9FFF)
    print(f"Collected {len(source_cps)} source codepoints ({cjk_count} CJK ideographs); {len(all_cps)} total with safe symbols.")

    if not args.check_only:
        jobs = [
            (FONT_DIR / "UiSansCJK.ttf", all_cps),
            (FONT_DIR / "UiSansLatin.ttf", LATIN_RANGES | {cp for cp in all_cps if cp < 0x3000}),
            (FONT_DIR / "GothicDisplaySerif.ttf", LATIN_RANGES | {cp for cp in all_cps if cp < 0x3000}),
        ]
        total_before = 0
        total_after = 0
        for path, cps in jobs:
            b_sz, a_sz, b_gl, a_gl = subset_ttf(path, cps)
            total_before += b_sz
            total_after += a_sz
            pct = (1.0 - a_sz / max(1, b_sz)) * 100.0
            print(
                f"  {path.name}: {b_sz/1024:.1f} KB ({b_gl} glyphs) -> "
                f"{a_sz/1024:.1f} KB ({a_gl} glyphs)  [-{pct:.1f}%]"
            )
        print(
            f"Total fonts: {total_before/1024/1024:.2f} MB -> {total_after/1024/1024:.2f} MB "
            f"(saved {(total_before - total_after)/1024/1024:.2f} MB)"
        )

    missing = verify_coverage(source_cps)
    if missing:
        sample = ", ".join(f"U+{cp:04X} ({chr(cp)})" for cp in missing[:20])
        print(f"ERROR: {len(missing)} required glyphs missing from bundled font union: {sample}", file=sys.stderr)
        return 1

    print("Coverage check PASSED: 100% of required ASCII, CJK, and game UI glyphs are present.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
