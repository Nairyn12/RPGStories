# -*- coding: utf-8 -*-
import pathlib, sys, shutil
import win32com.client as win32
from docx import Document

sys.stdout.reconfigure(encoding="utf-8")
SRC = pathlib.Path(r"C:\Надежда\КВН")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
OUT = ROOT / "extra"
OUT.mkdir(exist_ok=True)
names_doc = [
    "Бланк жюри - Кубок Деда Мороза 22.docx",
    "Бланк жюри - Кубок Деда Мороза 23.docx",
    "Бланк жюри - Битва школ 22.docx",
    "Схема ведущего для Кубка Деда Мороза 2022 - Юниорка.doc",
    "Схема ведущего для Кубка Деда Мороза 2023 - Юниорка.doc",
    "Схема ведущего для Открытия сезона 2025 - Юниорка.doc",
    "Бланк жюри - открытие сезона 26.docx",
    "Бланк жюри - Полуфинал 26.docx",
]
for n in names_doc:
    p = SRC / n
    print("EXISTS" if p.exists() else "MISSING", n)

word = win32.DispatchEx("Word.Application")
word.Visible = False
word.DisplayAlerts = 0
try:
    for n in names_doc:
        p = SRC / n
        if not p.exists():
            continue
        if p.suffix.lower() == ".docx":
            doc = Document(p)
            out = OUT / (p.stem + ".txt")
            lines = [f"[P{i:03d}] {q.text}" for i, q in enumerate(doc.paragraphs)]
            for ti, t in enumerate(doc.tables):
                lines.append(f"--TABLE {ti}")
                for r in t.rows:
                    lines.append(" || ".join(c.text.replace("\n", " / ") for c in r.cells))
            out.write_text("\n".join(lines), encoding="utf-8")
            print("DCX", n, "->", out.name)
        else:
            d = word.Documents.Open(str(p), ConfirmConversions=False, ReadOnly=True, AddToRecentFiles=False)
            txt = d.Content.Text
            out = OUT / (p.stem + ".txt")
            out.write_text(txt, encoding="utf-8")
            print("DOC", n, "->", out.name)
            d.Close(False)
finally:
    word.Quit(False)
