# -*- coding: utf-8 -*-
import pathlib, sys
from docx import Document
from docx.oxml.ns import qn
from lxml import etree

sys.stdout.reconfigure(encoding="utf-8")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
CONV = ROOT / "converted"

def x(el):
    return etree.tostring(el, encoding="unicode").split(">", 1)[-1][:300].replace("\n", " ") if el is not None else None

def fmt_run(r):
    bits = []
    if r.font.name: bits.append(str(r.font.name))
    if r.font.size: bits.append(f"{r.font.size.pt:g}pt")
    if r.bold: bits.append("B")
    if r.italic: bits.append("I")
    if r.underline: bits.append("U")
    try:
        if r.font.color and r.font.color.rgb: bits.append(f"#{r.font.color.rgb}")
    except Exception: pass
    return ",".join(bits)

def pxml(p):
    pPr = p._p.pPr
    if pPr is None: return ""
    parts = []
    for tag in ["w:jc", "w:spacing", "w:ind", "w:rPr", "w:pStyle", "w:sectPr"]:
        e = pPr.find(qn(tag))
        if e is not None:
            parts.append(tag + "=" + etree.tostring(e, encoding="unicode").split(">",1)[-1][:160].replace("\n"," "))
    return " ; ".join(parts)

def dump(fname):
    print("\n" + "=" * 110)
    print("FILE", fname)
    doc = Document(CONV / fname)
    for s in doc.sections:
        print("SECTION", round(s.page_width.cm,2), "x", round(s.page_height.cm,2), "margins L/R/T/B", round(s.left_margin.cm,2), round(s.right_margin.cm,2), round(s.top_margin.cm,2), round(s.bottom_margin.cm,2), "orient", s.orientation)
        print("  header:", [p.text for p in s.header.paragraphs], "footer:", [p.text for p in s.footer.paragraphs])
    print("PARAGRAPHS:")
    for i, p in enumerate(doc.paragraphs):
        pf = p.paragraph_format
        runs_desc = " | ".join(f"'{r.text}'[{fmt_run(r)}]" for r in p.runs)
        print(f" P{i:02d} align={p.alignment} style={p.style.name} before={pf.space_before.pt if pf.space_before else None} after={pf.space_after.pt if pf.space_after else None} line={pf.line_spacing} first={round(pf.first_line_indent.cm,2) if pf.first_line_indent else None} left={round(pf.left_indent.cm,2) if pf.left_indent else None} :: {runs_desc}")
        print("     pPr:", pxml(p)[:400])
    for ti, table in enumerate(doc.tables):
        print("TABLE", ti, "style", table.style.name if table.style else None, "rows", len(table.rows), "cols", len(table.columns), "alignment", table.alignment)
        tblPr = table._tbl.tblPr
        print("  tblPr:", x(tblPr)[:700])
        grid = table._tbl.tblGrid
        print("  grid:", [c.get(qn('w:w')) for c in grid.findall(qn('w:gridCol'))])
        for ri, row in enumerate(table.rows):
            trPr = row._tr.get_or_add_trPr()
            h = trPr.find(qn('w:trHeight'))
            print(f"  ROW {ri:02d} height={row.height} trHeight={h.get(qn('w:val')) if h is not None else None} rule={h.get(qn('w:hRule')) if h is not None else None}")
            seen = set()
            for ci, cell in enumerate(row.cells):
                if id(cell._tc) in seen: continue
                seen.add(id(cell._tc))
                tcPr = cell._tc.tcPr
                w = tcPr.find(qn('w:tcW')) if tcPr is not None else None
                shd = tcPr.find(qn('w:shd')) if tcPr is not None else None
                va = tcPr.find(qn('w:vAlign')) if tcPr is not None else None
                mar = tcPr.find(qn('w:tcMar')) if tcPr is not None else None
                print(f"    C{ci} w={round(cell.width.cm,2) if cell.width else None}cm tcW={w.get(qn('w:w')) if w is not None else None} shd={shd.get(qn('w:fill')) if shd is not None else None} vAlign={va.get(qn('w:val')) if va is not None else None} mar={x(mar) if mar is not None else None}")
                for pi, p in enumerate(cell.paragraphs):
                    pf = p.paragraph_format
                    runs_desc = " | ".join(f"'{r.text}'[{fmt_run(r)}]" for r in p.runs)
                    print(f"      P{pi} align={p.alignment} style={p.style.name} before={pf.space_before.pt if pf.space_before else None} after={pf.space_after.pt if pf.space_after else None} line={pf.line_spacing} :: {runs_desc}")
    st = doc.styles["Normal"]
    print("Normal style font:", st.font.name, st.font.size.pt if st.font.size else None, st.font.bold)

for fn in ["Бланк жюри - Кубок Деда Мороза 24.docx", "Бланк жюри - Финал 26.docx"]:
    dump(fn)
