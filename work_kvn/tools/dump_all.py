# -*- coding: utf-8 -*-
import sys, pathlib
from docx import Document

sys.stdout.reconfigure(encoding="utf-8")
CONV = pathlib.Path(__file__).parent.parent.resolve() / "converted"

for p in sorted(CONV.glob("*.docx")):
    print("\n" + "=" * 100)
    print("FILE:", p.name)
    doc = Document(p)
    print("SECTIONS:", len(doc.sections), "PARAS:", len(doc.paragraphs), "TABLES:", len(doc.tables))
    for i, sec in enumerate(doc.sections):
        print("  SEC", i, "size", sec.page_width, sec.page_height, "margins", sec.left_margin, sec.right_margin, sec.top_margin, sec.bottom_margin)
    for i, para in enumerate(doc.paragraphs):
        t = para.text.replace("\t", "\\t").replace("\n", "\\n")
        if t.strip() or True:
            print(f"[P{i:03d}] {t}")
    for ti, table in enumerate(doc.tables):
        print(f"--- TABLE {ti}: rows={len(table.rows)} cols={len(table.columns)}")
        for ri, row in enumerate(table.rows):
            cells = []
            for ci, cell in enumerate(row.cells):
                cells.append(cell.text.replace("\n", " / ").replace("\t", " "))
            print(f"  R{ri}: {cells}")
