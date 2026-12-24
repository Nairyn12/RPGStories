# -*- coding: utf-8 -*-
import pathlib, sys, fitz
sys.stdout.reconfigure(encoding="utf-8")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
QA = ROOT / "qa"
for pdf in sorted(QA.glob("*.pdf")):
    doc = fitz.open(pdf)
    print(pdf.name, "pages", len(doc))
    for i, page in enumerate(doc):
        pix = page.get_pixmap(dpi=130)
        out = QA / f"{pdf.stem}_p{i+1}.png"
        pix.save(out)
        print(" ", out.name, pix.width, pix.height)
