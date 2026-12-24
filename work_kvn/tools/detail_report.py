# -*- coding: utf-8 -*-
import pathlib, sys
from docx import Document
from docx.oxml.ns import qn
from lxml import etree

ROOT = pathlib.Path(__file__).parent.parent.resolve()
CONV = ROOT / "converted"
OUT = ROOT / "reports"
OUT.mkdir(exist_ok=True)

def runfmt(r):
    bits = []
    if r.font.name: bits.append(r.font.name)
    if r.font.size: bits.append(f"{r.font.size.pt:g}pt")
    if r.bold: bits.append("B")
    if r.italic: bits.append("I")
    if r.underline: bits.append("U")
    if r.font.all_caps: bits.append("CAPS")
    return "+".join(bits) or "inherit"

def dump_key(fn, out):
    p = CONV / fn
    if not p.exists():
        p = pathlib.Path(r"C:\Надежда\КВН") / fn
    doc = Document(p)
    s = doc.sections[0]
    out.write(f"FILE: {fn}\n")
    out.write(f"page {s.page_width.cm:.2f}x{s.page_height.cm:.2f} margins {s.left_margin.cm:.2f}/{s.right_margin.cm:.2f}/{s.top_margin.cm:.2f}/{s.bottom_margin.cm:.2f}\n")
    out.write(f"Normal style: font={doc.styles['Normal'].font.name} size={doc.styles['Normal'].font.size.pt if doc.styles['Normal'].font.size else None}\n")
    for i, p in enumerate(doc.paragraphs):
        pf = p.paragraph_format
        runs = " | ".join(f"«{r.text}»[{runfmt(r)}]" for r in p.runs)
        out.write(f"P{i:02d} align={p.alignment} first={pf.first_line_indent.cm if pf.first_line_indent else None} left={pf.left_indent.cm if pf.left_indent else None} line={pf.line_spacing} before={pf.space_before.pt if pf.space_before else None} after={pf.space_after.pt if pf.space_after else None} :: {runs}\n")
    for ti, table in enumerate(doc.tables):
        out.write(f"TABLE {ti} {len(table.rows)}x{len(table.columns)} style={table.style.name if table.style else None}\n")
        for ri, row in enumerate(table.rows):
            trPr = row._tr.trPr
            h = trPr.find(qn("w:trHeight")) if trPr is not None else None
            ht = f" trHeight={h.get(qn('w:val'))}/{h.get(qn('w:hRule'))}" if h is not None else ""
            out.write(f" R{ri}{ht}\n")
            for ci, cell in enumerate(row.cells):
                out.write(f"  C{ci} w={cell.width.cm if cell.width else None:.2f}cm\n")
                for pi, p in enumerate(cell.paragraphs):
                    pf = p.paragraph_format
                    runs = " | ".join(f"«{r.text}»[{runfmt(r)}]" for r in p.runs)
                    out.write(f"   P{pi} align={p.alignment} first={pf.first_line_indent.cm if pf.first_line_indent else None} line={pf.line_spacing} :: {runs}\n")
    out.write("\n")

for fn, key in [
    ("Бланк жюри - Кубок Деда Мороза 24.docx", "blank_kubok24"),
    ("Бланк жюри - открытие сезона 26.docx", "blank_opening26"),
    ("Бланк жюри - Финал 26.docx", "blank_final26"),
    ("Схема ведущего для Кубка Деда Мороза 2024 - Юниорка.docx", "scheme_kubok24"),
]:
    with open(OUT / f"{key}_detail.txt", "w", encoding="utf-8") as f:
        dump_key(fn, f)
print("done")
