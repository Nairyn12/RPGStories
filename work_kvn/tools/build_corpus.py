# -*- coding: utf-8 -*-
import pathlib, sys, re
import win32com.client as win32
from docx import Document

sys.stdout.reconfigure(encoding="utf-8")
SRC = pathlib.Path(r"C:\Надежда\КВН")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
OUT = ROOT / "corpus"
OUT.mkdir(exist_ok=True)

files = []
for p in sorted(SRC.iterdir()):
    if not p.is_file() or p.name.startswith("~$"):
        continue
    if p.suffix.lower() in (".doc", ".docx") and (
        p.name.startswith("Схема ведущего") or p.name.startswith("Бланк жюри") or p.name in ("Итоги Кубка ДМ.docx", "Для ведомости к Кубок ДМ 2022.docx")
    ):
        files.append(p)

word = win32.DispatchEx("Word.Application")
word.Visible = False
word.DisplayAlerts = 0
try:
    for p in files:
        txt_path = OUT / (p.stem + ".txt")
        try:
            if p.suffix.lower() == ".docx":
                doc = Document(p)
                lines = [q.text for q in doc.paragraphs]
                for ti, t in enumerate(doc.tables):
                    lines.append(f"--TABLE {ti}")
                    for r in t.rows:
                        lines.append(" || ".join(c.text.replace("\n", " / ") for c in r.cells))
                txt_path.write_text("\n".join(lines), encoding="utf-8")
            else:
                d = word.Documents.Open(str(p), ConfirmConversions=False, ReadOnly=True, AddToRecentFiles=False)
                t = d.Content.Text
                txt_path.write_text(t, encoding="utf-8")
                d.Close(False)
        except Exception as e:
            print("ERR", p.name, e)
finally:
    word.Quit(False)

print("corpus files:", len(list(OUT.glob("*.txt"))))
keys = ["степанова", "валерия", "михайлова", "александра", "исаков", "иван", "ерохина", "варвара", "островерхова", "остроЕрхова", "галина", "люсьеновна", "литвиненко", "александр"]
print("\n=== NAME MATCHES ===")
for p in sorted(OUT.glob("*.txt")):
    t = p.read_text(encoding="utf-8", errors="ignore")
    for line in t.splitlines():
        low = line.lower()
        if any(k.lower() in low for k in ["степанова", "михайлова", "исаков", "ерохина", "островерхова", "литвиненко"]):
            s = line.strip()
            if s:
                print(f"[{p.stem}] {s[:700]}")
