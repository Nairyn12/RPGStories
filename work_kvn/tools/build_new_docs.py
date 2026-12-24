# -*- coding: utf-8 -*-
"""Build the new jury blank and host scheme for KVN Cup of Ded Moroz 2026."""
import pathlib
import sys
from docx import Document
from docx.shared import Pt, Cm
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.oxml.ns import qn

ROOT = pathlib.Path(__file__).parent.parent.resolve()
OUT = ROOT / "output"
OUT.mkdir(exist_ok=True)

FONT = "Times New Roman"

TEAMS_OUTSIDE = [
    "Сборная 2-й школы",
    "Сборная ПТЛ",
    "Сборная ПГЛ и лицея № 10",
]
TEAMS_GREETING = [
    "«Френдзона» (Сборная 28-й гимназии и 47-й школы)",
    "«Друзья-лентяи» (Сборная Альтера)",
    "«Не бывшие» (Сборная разных школ)",
    "«ООО СПС» (Сборная разных школ)",
    "«А можно заново» (Сборная 12-й школы)",
    "«Джекпот» (Сборная Лицея «Развитие»)",
    "«Звёздный час» (Сборная лицея № 20)",
    "«Иришкины дети» (Сборная лицея № 21)",
    "«Фикусы» (Сборная лицея № 22)",
]
TEAMS_VIDEO = [
    "Сборная Ольгинской гимназии",
    "«Вояж» (Сборная разных школ)",
    "«Дорожножелезники» (выпускники лиги)",
]
JURY = [
    "Степанова Валерия Валерьевна, заместитель начальника отдела общего и дополнительного образования Управления образования Администрации города Пскова",
    "Михайлова Александра, выпускница Гремячей лиги КВН, участница команды КВН «Камбаламба»",
    "Исаков Иван, участник команды КВН «Камбаламба», финалист Первой лиги Творческого объединения АМиК, участник Премьер-лиги ТО",
    "Ерохина Варвара, выпускница Гремячки, участница команды КВН «Чай с мёдом»",
    "Островерхова Галина Люсьеновна, заместитель директора Детского центра «Надежда», хороший друг Гремячей лиги КВН",
    "Литвиненко Александр, псковский стендапер, в прошлом тренер КВН, участник команды КВН «Кто эти люди?» и старый добрый друг Гремячей лиги",
]


def style_run(run, size=10.0, bold=False, italic=False, underline=False):
    run.font.name = FONT
    run.font.size = Pt(size)
    run.bold = bold
    run.italic = italic
    run.underline = underline
    rPr = run._element.get_or_add_rPr()
    rFonts = rPr.find(qn("w:rFonts"))
    if rFonts is None:
        rFonts = rPr.makeelement(qn("w:rFonts"), {})
        rPr.insert(0, rFonts)
    for attr in ("w:ascii", "w:hAnsi", "w:cs", "w:eastAsia"):
        rFonts.set(qn(attr), FONT)
    return run


def add_par(container, text="", *, size=10.0, bold=False, italic=False, underline=False,
            align=None, first_line=None, line=1.0, before=0, after=0):
    p = container.add_paragraph()
    pf = p.paragraph_format
    if align is not None:
        p.alignment = align
    if first_line is not None:
        pf.first_line_indent = Cm(first_line)
    pf.line_spacing = line
    pf.space_before = Pt(before)
    pf.space_after = Pt(after)
    if text:
        r = p.add_run(text)
        style_run(r, size=size, bold=bold, italic=italic, underline=underline)
    else:
        # keep paragraph mark font consistent
        r = p.add_run("")
        style_run(r, size=size, bold=bold, italic=italic, underline=underline)
    return p


def add_mixed_par(doc, parts, *, align=None, first_line=None, line=1.0, before=0, after=0):
    """parts: list of (text, size, bold, italic, underline)"""
    p = doc.add_paragraph()
    pf = p.paragraph_format
    if align is not None:
        p.alignment = align
    if first_line is not None:
        pf.first_line_indent = Cm(first_line)
    pf.line_spacing = line
    pf.space_before = Pt(before)
    pf.space_after = Pt(after)
    for text, size, bold, italic, underline in parts:
        r = p.add_run(text)
        style_run(r, size=size, bold=bold, italic=italic, underline=underline)
    return p


def new_document(normal_size):
    doc = Document()
    st = doc.styles["Normal"]
    st.font.name = FONT
    st.font.size = Pt(normal_size)
    rPr = st.element.get_or_add_rPr()
    rFonts = rPr.find(qn("w:rFonts"))
    if rFonts is None:
        rFonts = rPr.makeelement(qn("w:rFonts"), {})
        rPr.insert(0, rFonts)
    for attr in ("w:ascii", "w:hAnsi", "w:cs", "w:eastAsia"):
        rFonts.set(qn(attr), FONT)
    return doc


# ---------------------------------------------------------------------------
# 1. Jury blank
# ---------------------------------------------------------------------------
def build_blank():
    doc = new_document(12)
    sec = doc.sections[0]
    sec.page_width = Cm(21.0)
    sec.page_height = Cm(29.7)
    sec.left_margin = Cm(1.5)
    sec.right_margin = Cm(1.5)
    sec.top_margin = Cm(0.5)
    sec.bottom_margin = Cm(0.5)
    sec.header_distance = Cm(0.0)
    sec.footer_distance = Cm(0.0)

    add_par(doc, "Фестиваль на Кубок Деда Мороза 2026", size=16, bold=True,
            align=WD_ALIGN_PARAGRAPH.CENTER)
    add_par(doc, "Юниор-лиги КВН «Гремячка»", size=16, bold=True,
            align=WD_ALIGN_PARAGRAPH.CENTER)
    add_par(doc, "Тема сезона: «Молодо-зелено» + Новый год", size=14, bold=True,
            align=WD_ALIGN_PARAGRAPH.CENTER)
    add_par(doc, "", size=10, align=WD_ALIGN_PARAGRAPH.CENTER)
    add_par(doc, "НОМИНАЦИИ", size=12)
    add_par(doc, "Лучший актер__________________________________________________", size=12)
    add_par(doc, "Лучшая актриса________________________________________________", size=12)
    add_par(doc, "Приз симпатий жюри___________________________________________", size=12)
    add_mixed_par(doc, [
        ("Член жюри ", 14, True, False, False),
        ("___________________________________/__________________", 12, True, False, False),
    ])

    rows = []
    rows.append(("header", "Кубок Деда Мороза - команды", "Результат"))
    rows.append(("group", "ВНЕ КОНКУРСА"))
    for t in TEAMS_OUTSIDE:
        rows.append(("team", t))
    rows.append(("group", "ПРИВЕТСТВИЕ — В КОНКУРСЕ"))
    for t in TEAMS_GREETING:
        rows.append(("team", t))
    rows.append(("group", "ВИДЕОКОНКУРС — В КОНКУРСЕ"))
    for t in TEAMS_VIDEO:
        rows.append(("team", t))

    table = doc.add_table(rows=len(rows), cols=2)
    table.style = "Table Grid"
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.autofit = False
    widths = [Cm(12.6), Cm(5.4)]
    tblPr = table._tbl.tblPr
    tblW = tblPr.find(qn("w:tblW"))
    if tblW is not None:
        tblW.set(qn("w:w"), "10205")
        tblW.set(qn("w:type"), "dxa")
    layout = tblPr.find(qn("w:tblLayout"))
    if layout is None:
        layout = tblPr.makeelement(qn("w:tblLayout"), {})
        tblPr.append(layout)
    layout.set(qn("w:type"), "fixed")

    for ri, row in enumerate(rows):
        tr = table.rows[ri]
        kind = row[0]
        if kind == "header":
            tr.height = Cm(0.9)
        elif kind == "group":
            tr.height = Cm(0.7)
        else:
            tr.height = Cm(0.95)
        if kind == "group":
            cell = tr.cells[0].merge(tr.cells[1])
            cell.width = Cm(18.0)
            p = cell.paragraphs[0]
            p.alignment = WD_ALIGN_PARAGRAPH.CENTER
            p.paragraph_format.space_before = Pt(2)
            p.paragraph_format.space_after = Pt(2)
            p.paragraph_format.line_spacing = 1.0
            r = p.add_run(row[1])
            style_run(r, size=12, bold=True)
        else:
            for ci in range(2):
                cell = tr.cells[ci]
                cell.width = widths[ci]
                p = cell.paragraphs[0]
                p.alignment = WD_ALIGN_PARAGRAPH.CENTER
                p.paragraph_format.space_before = Pt(1)
                p.paragraph_format.space_after = Pt(1)
                p.paragraph_format.line_spacing = 1.0
                if kind == "header":
                    r = p.add_run(row[ci + 1])
                    style_run(r, size=14, bold=True)
                else:
                    # team name in first cell, result cell stays empty
                    r = p.add_run(row[1] if ci == 0 else "")
                    style_run(r, size=12)

    out = OUT / "Бланк жюри - Кубок Деда Мороза 26.docx"
    doc.save(out)
    print("saved", out)


# ---------------------------------------------------------------------------
# 2. Host scheme
# ---------------------------------------------------------------------------
def build_scheme():
    doc = new_document(10)
    sec = doc.sections[0]
    sec.page_width = Cm(21.0)
    sec.page_height = Cm(29.7)
    sec.left_margin = Cm(0.5)
    sec.right_margin = Cm(0.5)
    sec.top_margin = Cm(0.5)
    sec.bottom_margin = Cm(0.75)
    sec.header_distance = Cm(0.0)
    sec.footer_distance = Cm(0.0)

    def p(text, *, italic=False, bold=False, underline=False, first=1.0, size=10,
          align=WD_ALIGN_PARAGRAPH.JUSTIFY, after=0, before=0, keep_next=False,
          page_break=False):
        par = add_par(doc, text, size=size, bold=bold, italic=italic, underline=underline,
                      align=align, first_line=first, line=1.0, before=before, after=after)
        par.paragraph_format.keep_with_next = keep_next
        par.paragraph_format.page_break_before = page_break
        return par

    def blank():
        p("", first=1.0, align=None)

    def heading(text, *, page_break=False):
        p(text, bold=True, first=1.0, align=WD_ALIGN_PARAGRAPH.LEFT, before=4, after=2,
          keep_next=True, page_break=page_break)

    def team(text, *, bold=True):
        p(text, bold=bold, first=1.0, align=WD_ALIGN_PARAGRAPH.LEFT, before=4, keep_next=True)

    def remark(text):
        p(text, italic=True, first=1.0)

    # --- Opening ---------------------------------------------------------
    p("Приветствие зала", align=WD_ALIGN_PARAGRAPH.LEFT, first=1.0)
    blank()
    p("Сначала танцы от танцевального коллектива", first=1.0)
    remark("(выход ведущего, пафосная музыка)")
    blank()
    p("Добрый вечер, уважаемые зрители, члены жюри, болельщики и все-все-все, кто сегодня пришёл к нам на игру! Это уже восьмой Фестиваль на Кубок Деда Мороза! Начали мы эту традицию в декабре 2013 года, продолжили с декабря 2018 года, пропустили два года из-за ковида, и с 2022 года Фестиваль проводится ежегодно!")
    p("Этой игрой мы встречаем наступающий Новый 2027-й год! Игра является этапом общего сезона Юниор-лиги КВН «Гремячка», и гремячевские команды зарабатывают не только места, но и рейтинг в сезоне, чтобы получить право сойтись в финальной игре за звание лучшей команды 2026-2027 учебного года!")
    p("Итак, у нас сегодня 15 команд: 12 из них поборются за призовые места — девять покажут классическое приветствие, а три представят видеоконкурс, — и ещё три команды выступят вне конкурса. Давайте уже звать их на сцену!")
    blank()
    remark("(команды вереницей под другую пафосную музыку выходят на сцену в запланированном порядке.)")
    blank()
    p("Вне конкурса:", align=WD_ALIGN_PARAGRAPH.LEFT)
    for i, t in enumerate(TEAMS_OUTSIDE, 1):
        p(f"{i}. {t}", align=WD_ALIGN_PARAGRAPH.LEFT)
    blank()
    p("В конкурсе — приветствие:", align=WD_ALIGN_PARAGRAPH.LEFT)
    for i, t in enumerate(TEAMS_GREETING, 1):
        # Split "«Name» (school)" into a readable list entry
        p(f"{i}. {t}", align=WD_ALIGN_PARAGRAPH.LEFT)
    blank()
    p("Видеоконкурс:", align=WD_ALIGN_PARAGRAPH.LEFT)
    for i, t in enumerate(TEAMS_VIDEO, 1):
        p(f"{i}. {t}", align=WD_ALIGN_PARAGRAPH.LEFT)
    blank()
    p("Ну что, все участники на сцене. Я предлагаю проверить, готовы ли болельщики поддержать их!")
    remark("(в том же порядке)")
    p("Судя по всему, болельщик готов. Ну что ж, ни пуха, ни пера! К чёрту! Команды готовятся к выступлению.")
    remark("(музыка, пока команды уходят)")
    blank()
    p("Перед тем, как начнёт выступать первая команда, расскажу немного о схеме игры. Сначала на сцене — команды вне конкурса: они покажут приветствия в качестве почётных гостей. Затем мы перейдём к конкурсной программе: девять команд отыграют приветствия, после чего мы посмотрим видеоконкурс от ещё трёх команд. Пока жюри будет определять лучшие команды, заполнять дипломы и прочее, состоится разминка с залом, так что готовьте свои вопросы и не бойтесь выходить на сцену, уважаемый зритель!")
    blank()
    p("А ещё сегодня мы определим лучшего актёра, лучшую актрису и приз симпатий жюри. Приз симпатий жюри получит команда, которая не заняла призовых мест, но оставила в сердцах членов жюри самые тёплые и хорошие впечатления от своего выступления!")
    blank()

    # --- Greeting: outside competition -----------------------------------
    heading("ПРИВЕТСТВИЕ. ВНЕ КОНКУРСА")
    team("ПЕРВАЯ КОМАНДА — Сборная 2-й школы (вне конкурса)")
    blank()
    team("ВТОРАЯ КОМАНДА — Сборная ПТЛ (вне конкурса)")
    blank()
    team("ТРЕТЬЯ КОМАНДА — Сборная ПГЛ и лицея № 10 (вне конкурса)")
    blank()
    p("Ну что же, гости открыли наш Фестиваль! А теперь переходим к конкурсной программе — и первыми на сцену выходят те, кто борется за призовые места!")
    blank()

    # --- Greeting: competition --------------------------------------------
    heading("ПРИВЕТСТВИЕ. В КОНКУРСЕ")
    greeting_teams = [
        ("ЧЕТВЁРТАЯ КОМАНДА", TEAMS_GREETING[0]),
        ("ПЯТАЯ КОМАНДА", TEAMS_GREETING[1]),
        ("ШЕСТАЯ КОМАНДА", TEAMS_GREETING[2]),
        ("СЕДЬМАЯ КОМАНДА", TEAMS_GREETING[3]),
        ("ВОСЬМАЯ КОМАНДА", TEAMS_GREETING[4]),
        ("ДЕВЯТАЯ КОМАНДА", TEAMS_GREETING[5]),
        ("ДЕСЯТАЯ КОМАНДА", TEAMS_GREETING[6]),
        ("ОДИННАДЦАТАЯ КОМАНДА", TEAMS_GREETING[7]),
        ("ДВЕНАДЦАТАЯ КОМАНДА", TEAMS_GREETING[8]),
    ]
    interstitials = [
        # after 4th team — introduce jury
        [
            "А теперь познакомимся с нашим судейским составом:",
            *[f"— {j}" for j in JURY],
        ],
        # after 5th team — theme
        [
            "Тема всего сезона в Юниор-лиге КВН «Гремячка» — «Молодо-зелено». А на Кубке Деда Мороза к этой теме присоединяется ещё и тема Нового года, что вполне логично. Эта информация может оказаться полезной и членам жюри, и зрителям — чтобы понимать, почему команды шутят на те или иные темы.",
        ],
        # after 6th team — final
        [
            "Юниор-лига КВН «Гремячка» проведёт финал ориентировочно в конце апреля — мае. По его итогам определится победитель сезона и будет приниматься решение о том, какая команда продолжит представлять лигу на следующих этапах.",
        ],
        # after 7th team — semifinals
        [
            "Далее по сезону, в конце февраля, если не будет форс-мажоров, мы отыграем полуфиналы. По их результатам, а также по результатам всех игр сезона, мы наберём финалистов.",
        ],
        # after 8th team — jury advisory mode / warm-up
        [
            "Жюри сегодня не выставляет оценки: решение принимается в совещательном режиме. А пока члены жюри будут определять победителей и заполнять дипломы, мы проведём интерактив с залом по типу конкурса «Разминка». Готовьте свои каверзные вопросы — команды по идее должны дать на них смешные ответы!",
        ],
        # after 9th team — thanks venue
        [
            "А перед тем, как мы двинемся дальше, хочется поблагодарить администрацию Дома молодёжи за предоставленный зал. Также нас просили оставить зал в порядке и чистоте, в которых он был до начала мероприятия.",
            "Ну что же, переходим к следующему выступлению!",
        ],
        # after 10th team — Astra Video announcement
        [
            "Объявление: в конце января творческая компания «Астра Видео» проводит ежегодный Фестиваль КВН ко Дню студента. Очень многих, кого вы увидите сегодня, вы сможете увидеть и на следующем Фестивале!",
        ],
        # after 11th team — Nadezhda thanks
        [
            "Также слова благодарности хочется высказать Гусаковой Ольге Геннадьевне и Детскому центру «Надежда» за организационную и финансовую поддержку Фестиваля.",
        ],
        # after 12th team — committee + Astra thanks
        [
            "Как организатор Юниор-лиги КВН «Гремячка» хочу поблагодарить Комитет по физической культуре, спорту и делам молодёжи за помощь в организации и проведении Фестиваля. Поддержка молодёжи и КВН-движения в нашем городе очень важна — я бы даже сказал, крайне! Большое вам человеческое спасибо за то, что мы можем проводить такие масштабные мероприятия.",
            "Отдельную благодарность хочется высказать Творческой компании «Астра Видео» и лично Елене Сергеевне Моряковой. Общие мероприятия двух организаций детского КВН в Пскове — важные шаги по развитию этого движения!",
        ],
    ]
    for idx, (label, team_name) in enumerate(greeting_teams):
        team(f"{label} — {team_name}")
        blank()
        for j, txt in enumerate(interstitials[idx]):
            if idx == 0:
                # keep the jury introduction and all six names on one page
                p(txt, keep_next=(j < len(interstitials[idx]) - 1))
            else:
                p(txt)
        if idx < len(greeting_teams) - 1:
            blank()

    # --- Video contest ----------------------------------------------------
    blank()
    p("Ну что же, все приветствия отыграны! Но конкурсная программа на этом не заканчивается — нас ждёт видеоконкурс!")
    blank()
    heading("ВИДЕОКОНКУРС", page_break=True)
    p("Три команды подготовили видеоработы. Давайте посмотрим их вместе — и, конечно, поддержим авторов аплодисментами!")
    blank()
    for i, (label, t) in enumerate(zip(["Видео первое", "Видео второе", "Видео третье"], TEAMS_VIDEO)):
        p(f"{label} — {t}.", bold=True, align=WD_ALIGN_PARAGRAPH.LEFT)
        remark("(просмотр видеоролика)")
        blank()

    # --- Warm-up and finale ------------------------------------------------
    p("Ну что, все команды отыграли, теперь пришло время жюри оценивать выступления, а мы переходим к разминке с залом!")
    blank()
    heading("РАЗМИНКА")
    p("— вопросы из зала (6–8 штук), ответы, статуи. Помощники ведущего работают с микрофоном в зале.")
    blank()
    remark("Последнее слово от членов жюри. Дипломы подписывают и складывают вместе члены жюри; подарки, дипломы и Кубки вручают Исаков Иван и помощники организаторов.")
    blank()
    p("Сначала призовые места, потом номинации.")
    blank()
    remark("Тут нужна будет торжественная музыка под выход жюри на сцену.")
    blank()
    p("Ну что, друзья, Фестиваль подошёл к концу! С наступающим Новым годом!")
    blank()
    remark("(пафосная музыка на концовку)")

    out = OUT / "Схема ведущего для Кубка Деда Мороза 2026 - Юниорка.docx"
    doc.save(out)
    print("saved", out)


if __name__ == "__main__":
    build_blank()
    build_scheme()
