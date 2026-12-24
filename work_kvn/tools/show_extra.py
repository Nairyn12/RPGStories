# -*- coding: utf-8 -*-
import pathlib, sys
sys.stdout.reconfigure(encoding="utf-8")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
for p in sorted((ROOT / "extra").glob("*.txt")):
    print("\n" + "=" * 90)
    print(p.name)
    try:
        t = p.read_text(encoding="utf-8")
    except UnicodeDecodeError:
        t = p.read_text(encoding="cp1251")
    print(t.replace("\r", "\n")[:2500])
