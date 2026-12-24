# -*- coding: utf-8 -*-
import pathlib, sys, shutil, datetime
from docx import Document
import win32com.client as win32

sys.stdout.reconfigure(encoding="utf-8")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
OUT = ROOT / "output"
SRC = pathlib.Path(r"C:\Надежда\КВН")

blank_name = "Бланк жюри - Кубок Деда Мороза 26.docx"
scheme_docx = "Схема ведущего для Кубка Деда Мороза 2026 - Юниорка.docx"
scheme_doc = "Схема ведущего для Кубка Деда Мороза 2026 - Юниорка.doc"

# Validate docx
b = Document(OUT / blank_name)
print("BLANK paragraphs:", len(b.paragraphs), "tables:", len(b.tables), "rows:", len(b.tables[0].rows))
print("Blank headers:", [b.paragraphs[i].text for i in range(3)])
print("Table first row:", [c.text for c in b.tables[0].rows[0].cells])
all_blank_text = "\n".join(p.text for p in b.paragraphs) + "\n" + "\n".join(c.text for r in b.tables[0].rows for c in r.cells)
assert "header" not in all_blank_text.lower()
assert "2026" in all_blank_text and "Молодо-зелено" in all_blank_text

s = Document(OUT / scheme_docx)
print("SCHEME paragraphs:", len(s.paragraphs), "tables:", len(s.tables))
print("Scheme size:", round(s.sections[0].page_width.cm, 1), "x", round(s.sections[0].page_height.cm, 1))
scheme_text = "\n".join(p.text for p in s.paragraphs)
for key in ["восьмой Фестиваль", "2027-й год", "2026-2027", "Степанова Валерия Валерьевна", "Михайлова Александра", "Исаков Иван", "Ерохина Варвара", "Островерхова Галина Люсьеновна", "Литвиненко Александр", "ВИДЕОКОНКУРС", "РАЗМИНКА"]:
    assert key in scheme_text, key
print("All key strings present. Scheme words:", len(scheme_text.split()))

# Validate old .doc via Word
word = win32.DispatchEx("Word.Application")
word.Visible = False
word.DisplayAlerts = 0
try:
    d = word.Documents.Open(str(OUT / scheme_doc), ConfirmConversions=False, ReadOnly=True, AddToRecentFiles=False)
    print("DOC pages:", d.ComputeStatistics(2), "paragraphs:", d.Paragraphs.Count)
    # quick key check
    txt = d.Content.Text
    for key in ["ВИДЕОКОНКУРС", "РАЗМИНКА", "Степанова Валерия Валерьевна"]:
        assert key in txt, key
    d.Close(False)
finally:
    word.Quit(False)

# Copy to source folder (only new files, never overwrite existing)
targets = [blank_name, scheme_doc, scheme_docx]
for name in targets:
    dst = SRC / name
    if dst.exists():
        print("SKIP existing (will not overwrite):", dst)
    else:
        shutil.copy2(OUT / name, dst)
        print("COPIED ->", dst)
