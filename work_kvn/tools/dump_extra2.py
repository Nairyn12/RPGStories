# -*- coding: utf-8 -*-
import pathlib, sys
from docx import Document
sys.stdout.reconfigure(encoding="utf-8")
SRC = pathlib.Path(r"C:\Надежда\КВН")
files = [
    "Бланк жюри - открытие сезона 26.docx",
    "Бланк жюри - открытие сезона 25.docx",
    "Бланк жюри - Кубок Деда Мороза 22.docx",
    "Бланк жюри - Кубок Деда Мороза 23.docx",
    "Сборная в Питер 26-27\\Привуха на четверть-финалы 26.docx",
]
for fn in files:
    p = SRC / fn
    print("\n" + "=" * 100)
    print("FILE:", fn)
    doc = Document(p)
    print("GENERAL:")
    for i, q in enumerate(doc.paragraphs):
        print(f"[P{i:02d}] {q.text}")
    for ti, t in enumerate(doc.tables):
        print(f"-- TABLE {ti} ({len(t.rows)}x{len(t.columns)})")
        for ri, row in enumerate(t.rows):
            print(f"R{ri}: " + " || ".join(c.text.replace("\n", " / ") for c in row.cells))
