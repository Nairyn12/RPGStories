# -*- coding: utf-8 -*-
import pathlib, sys, collections
from docx import Document
sys.stdout.reconfigure(encoding="utf-8")
ROOT = pathlib.Path(__file__).parent.parent.resolve()
CONV = ROOT / "converted"
for fn in ["Схема ведущего для Кубка Деда Мороза 2024 - Юниорка.docx", "Схема ведущего для Открытия сезона 2026 - Юниорка.docx", "Схема ведущего для Финал 2025-2026 - Юниорка.docx"]:
    print("\n=====", fn)
    doc = Document(CONV / fn)
    s = doc.sections[0]
    print("page", round(s.page_width.cm,2), round(s.page_height.cm,2), "margins", [round(x.cm,2) for x in (s.left_margin,s.right_margin,s.top_margin,s.bottom_margin)])
    cnt = collections.Counter()
    for i,p in enumerate(doc.paragraphs):
        pf = p.paragraph_format
        for r in p.runs:
            cnt[(r.font.name, r.font.size.pt if r.font.size else None, bool(r.bold), bool(r.italic), bool(r.underline))] += 1
        if i < 12:
            print(i, "align", p.alignment, "style", p.style.name, "line", pf.line_spacing, "before", pf.space_before.pt if pf.space_before else None, "after", pf.space_after.pt if pf.space_after else None, "first", round(pf.first_line_indent.cm,2) if pf.first_line_indent else None, "|", p.text[:80])
    print("run formats:", cnt.most_common(10))
    st = doc.styles["Normal"]
    print("Normal:", st.font.name, st.font.size.pt if st.font.size else None, st.paragraph_format.line_spacing)
    # default rPr
    print("docDefaults:", doc.styles.element.xml[:1200].replace("\n"," ")[:800])
