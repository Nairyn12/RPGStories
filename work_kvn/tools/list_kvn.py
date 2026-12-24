# -*- coding: utf-8 -*-
import pathlib, sys, datetime
sys.stdout.reconfigure(encoding="utf-8")
SRC = pathlib.Path(r"C:\Надежда\КВН")
print("== root entries sorted by mtime ==")
for p in sorted(SRC.iterdir(), key=lambda x: x.stat().st_mtime, reverse=True)[:50]:
    dt = datetime.datetime.fromtimestamp(p.stat().st_mtime).strftime("%Y-%m-%d %H:%M")
    print(f"{dt}  {'DIR ' if p.is_dir() else 'FILE'}  {p.name}")
for d in SRC.iterdir():
    if d.is_dir() and ("26-27" in d.name or "Кубок" in d.name or "Деда" in d.name):
        print("\n== DIR:", d.name)
        for p in sorted(d.iterdir(), key=lambda x: x.stat().st_mtime, reverse=True):
            dt = datetime.datetime.fromtimestamp(p.stat().st_mtime).strftime("%Y-%m-%d %H:%M")
            print(f"  {dt}  {'DIR ' if p.is_dir() else 'FILE'}  {p.name}  ({p.stat().st_size})")
