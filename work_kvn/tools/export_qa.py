# -*- coding: utf-8 -*-
import pathlib, sys
import win32com.client as win32

sys.stdout.reconfigure(encoding="utf-8")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
OUT = ROOT / "output"
QA = ROOT / "qa"
QA.mkdir(exist_ok=True)

word = win32.DispatchEx("Word.Application")
word.Visible = False
word.DisplayAlerts = 0
try:
    for name in ["Бланк жюри - Кубок Деда Мороза 26.docx", "Схема ведущего для Кубка Деда Мороза 2026 - Юниорка.docx"]:
        src = OUT / name
        doc = word.Documents.Open(str(src), ConfirmConversions=False, ReadOnly=False, AddToRecentFiles=False)
        pages = doc.ComputeStatistics(2)  # wdStatisticPages
        words = doc.ComputeStatistics(0)
        print(name, "pages:", pages, "words:", words)
        pdf = QA / (src.stem + ".pdf")
        doc.ExportAsFixedFormat(str(pdf), 17)  # wdExportFormatPDF
        if name.startswith("Схема"):
            doc.SaveAs2(str(OUT / (src.stem + ".doc")), FileFormat=0)  # wdFormatDocument97
            print("saved doc", OUT / (src.stem + ".doc"))
        doc.Close(False)
finally:
    word.Quit(False)
