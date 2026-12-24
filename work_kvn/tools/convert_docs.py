# -*- coding: utf-8 -*-
import os, sys, shutil, pathlib, time
import win32com.client as win32

sys.stdout.reconfigure(encoding="utf-8")
SRC = pathlib.Path(r"C:\Надежда\КВН")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
INPUT = ROOT / "input"
CONV = ROOT / "converted"
INPUT.mkdir(exist_ok=True)
CONV.mkdir(exist_ok=True)

ATTACHED = [
    "Схема ведущего для Кубка Деда Мороза 2024 - Юниорка.doc",
    "Бланк жюри - Кубок Деда Мороза 24.docx",
    "Схема ведущего для Полуфинала 2024-2025 - Юниорка.doc",
    "Схема ведущего для Открытия сезона 2026 - Юниорка.doc",
    "Схема ведущего для Финал 2025-2026 - Юниорка.doc",
    "Схема ведущего для Полуфинала 2025-2026 - Юниорка.doc",
    "Бланк жюри - Финал 26.docx",
    "Схема ведущего для Финала 2024-2025 - Юниорка.doc",
]

# verify all exist
for name in ATTACHED:
    p = SRC / name
    print("EXISTS" if p.exists() else "MISSING", name, p.stat().st_size if p.exists() else "")
    if p.exists():
        shutil.copy2(p, INPUT / name)

# Also print all files in SRC containing key words for context
print("\nALL MATCHING IN SRC:")
for f in sorted(os.listdir(SRC)):
    if any(k.lower() in f.lower() for k in ["кубок", "бланк", "схема"]):
        print(" ", f)

# Convert docs with Word COM
word = win32.DispatchEx("Word.Application")
word.Visible = False
word.DisplayAlerts = 0
try:
    for name in ATTACHED:
        p = INPUT / name
        if not p.exists():
            continue
        ext = p.suffix.lower()
        out_docx = CONV / (p.stem + ".docx")
        out_txt = CONV / (p.stem + ".txt")
        print("\nOpening", name)
        doc = word.Documents.Open(str(p), ConfirmConversions=False, ReadOnly=True, AddToRecentFiles=False)
        try:
            # page count, tables, sections
            pages = doc.ComputeStatistics(2)  # wdStatisticPages
            print("  pages:", pages, "tables:", doc.Tables.Count, "paragraphs:", doc.Paragraphs.Count)
            doc.SaveAs2(str(out_docx), FileFormat=16)
            # extract text preserving paragraphs/tables in reading order
            text = doc.Content.Text
            out_txt.write_text(text, encoding="utf-8")
            print("  saved:", out_docx.name, out_txt.name)
        finally:
            doc.Close(False)
finally:
    word.Quit(False)
