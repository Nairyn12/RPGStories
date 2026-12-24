# -*- coding: utf-8 -*-
import pathlib, sys, zipfile, re
sys.stdout.reconfigure(encoding="utf-8")
SRC = pathlib.Path(r"C:\Надежда\КВН")
keys = ["Френдзона", "Друзья-лентяи", "Друзья лентяи", "Ольгинской", "Не бывшие", "Приветствие 26", "Степанова", "Ерохина", "Михайлова"]
print("== all files recursively (non-hidden) ==")
for p in sorted(SRC.rglob("*")):
    if p.is_file() and not p.name.startswith("~$"):
        try:
            rel = p.relative_to(SRC)
        except Exception:
            rel = p
        print(rel, p.stat().st_size)

print("\n== keyword scan ==")
for p in sorted(SRC.rglob("*")):
    if not p.is_file() or p.name.startswith("~$"):
        continue
    if p.suffix.lower() not in (".docx", ".doc", ".txt", ".rtf"):
        continue
    try:
        if p.suffix.lower() == ".docx":
            with zipfile.ZipFile(p) as z:
                xml = z.read("word/document.xml").decode("utf-8", "ignore")
            text = re.sub(r"<[^>]+>", "", xml)
        else:
            b = p.read_bytes()
            text = b.decode("utf-16le", "ignore") + "\n" + b.decode("cp1251", "ignore")
    except Exception as e:
        print("ERR", p, e)
        continue
    low = text.lower()
    found = [k for k in keys if k.lower() in low]
    if found:
        print(p.relative_to(SRC), "->", found)
