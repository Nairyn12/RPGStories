# -*- coding: utf-8 -*-
import pathlib, sys
sys.stdout.reconfigure(encoding="utf-8")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
keys = ["Френдзона", "Друзья-лентяи", "Ольгинской", "ПТЛ", "ПГЛ", "ПТПЛ", "28", "47", "12й", "12-й", "Развитие", "Джекпот", "Звездный", "Звёздный", "Иришкины", "Фикусы", "Вояж", "Дорожножелезники", "А можно заново", "Не бывшие", "СПС", "2й", "2-й", "вне конкурса", "Вне конкурса", "видеоконкурс", "Видеоконкурс", "ВИДЕО"]
for p in sorted((ROOT / "dump").glob("*.txt")):
    t = p.read_text(encoding="utf-8")
    hits = []
    for line in t.splitlines():
        low = line.lower()
        if any(k.lower() in low for k in keys):
            hits.append(line.strip())
    print("\n==", p.name, "hits", len(hits))
    for h in hits[:80]:
        print("  ", h[:400])
