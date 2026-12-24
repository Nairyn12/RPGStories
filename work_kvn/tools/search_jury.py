# -*- coding: utf-8 -*-
import pathlib, sys
sys.stdout.reconfigure(encoding="utf-8")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
keys = ["степанова", "валерия", "михайлова", "исаков", "ерохина", "варвара", "островерхова", "остроЕрхова", "галина", "люсьеновна", "литвиненко"]
for p in sorted((ROOT / "dump").glob("*.txt")):
    t = p.read_text(encoding="utf-8")
    hits = []
    for line in t.splitlines():
        low = line.lower()
        if any(k.lower() in low for k in keys):
            hits.append(line.strip())
    print("\n==", p.name)
    for h in hits:
        print("  ", h[:600])
