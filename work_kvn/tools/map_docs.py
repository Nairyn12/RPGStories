# -*- coding: utf-8 -*-
import pathlib, json, sys
from docx import Document
from docx.shared import RGBColor

ROOT = pathlib.Path(__file__).parent.parent.resolve()
CONV = ROOT / "converted"
DUMP = ROOT / "dump"
DUMP.mkdir(exist_ok=True)

MAP = {
    "blank_kubok24": "Бланк жюри - Кубок Деда Мороза 24.docx",
    "blank_final26": "Бланк жюри - Финал 26.docx",
    "scheme_kubok24": "Схема ведущего для Кубка Деда Мороза 2024 - Юниорка.docx",
    "scheme_polufinal2425": "Схема ведущего для Полуфинала 2024-2025 - Юниорка.docx",
    "scheme_opening26": "Схема ведущего для Открытия сезона 2026 - Юниорка.docx",
    "scheme_final2526": "Схема ведущего для Финал 2025-2026 - Юниорка.docx",
    "scheme_polufinal2526": "Схема ведущего для Полуфинала 2025-2026 - Юниорка.docx",
    "scheme_final2425": "Схема ведущего для Финала 2024-2025 - Юниорка.docx",
}

def color_hex(c):
    try:
        return str(c.rgb) if c and c.rgb else None
    except Exception:
        return None

def dump_formatting(doc):
    out = {"sections": [], "paragraphs": [], "tables": []}
    for s in doc.sections:
        out["sections"].append({
            "page_w": s.page_width, "page_h": s.page_height,
            "left": s.left_margin, "right": s.right_margin, "top": s.top_margin, "bottom": s.bottom_margin,
            "orientation": str(s.orientation),
            "header": [p.text for p in s.header.paragraphs],
            "footer": [p.text for p in s.footer.paragraphs],
        })
    for i, p in enumerate(doc.paragraphs):
        pf = p.paragraph_format
        runs = []
        for r in p.runs:
            runs.append({
                "t": r.text,
                "font": r.font.name,
                "size": r.font.size.pt if r.font.size else None,
                "bold": r.bold, "italic": r.italic, "underline": bool(r.underline) if r.underline is not None else None,
                "color": color_hex(r.font.color),
                "allcaps": r.font.all_caps,
            })
        out["paragraphs"].append({
            "i": i, "text": p.text, "style": p.style.name if p.style else None,
            "align": str(p.alignment) if p.alignment is not None else None,
            "before": pf.space_before.pt if pf.space_before else None,
            "after": pf.space_after.pt if pf.space_after else None,
            "line": pf.line_spacing,
            "first": pf.first_line_indent,
            "left": pf.left_indent, "right": pf.right_indent,
            "runs": runs,
        })
    for ti, table in enumerate(doc.tables):
        tbl = {"rows": len(table.rows), "cols": len(table.columns), "style": table.style.name if table.style else None, "cells": []}
        for ri, row in enumerate(table.rows):
            rdat = {"h": row.height, "cells": []}
            for ci, cell in enumerate(row.cells):
                cdat = {"text": cell.text, "width": cell.width, "paras": []}
                for p in cell.paragraphs:
                    runs = [{"t": r.text, "font": r.font.name, "size": r.font.size.pt if r.font.size else None, "bold": r.bold, "italic": r.italic, "color": color_hex(r.font.color)} for r in p.runs]
                    pf = p.paragraph_format
                    cdat["paras"].append({"text": p.text, "align": str(p.alignment) if p.alignment is not None else None, "style": p.style.name if p.style else None,
                                          "before": pf.space_before.pt if pf.space_before else None, "after": pf.space_after.pt if pf.space_after else None, "line": pf.line_spacing,
                                          "runs": runs})
                rdat["cells"].append(cdat)
            tbl["cells"].append(rdat)
        out["tables"].append(tbl)
    return out

for key, fname in MAP.items():
    doc = Document(CONV / fname)
    lines = []
    for i, p in enumerate(doc.paragraphs):
        lines.append(f"[P{i:03d}] {p.text}")
    for ti, table in enumerate(doc.tables):
        lines.append(f"--- TABLE {ti} ({len(table.rows)}x{len(table.columns)})")
        for ri, row in enumerate(table.rows):
            cells = [c.text.replace("\n", " / ") for c in row.cells]
            lines.append(f"R{ri}: " + " || ".join(cells))
    (DUMP / f"{key}.txt").write_text("\n".join(lines), encoding="utf-8")
    (DUMP / f"{key}.json").write_text(json.dumps(dump_formatting(doc), ensure_ascii=False, indent=1), encoding="utf-8")
    print("dumped", key)
