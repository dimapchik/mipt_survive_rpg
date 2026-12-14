"""Build the submission PDFs from the maintained Markdown and HTML sources.

Requires reportlab. Fonts: Arial on Windows or DejaVu Sans on Linux.
Run from any directory: python scripts/build-submission-pdfs.py
"""
from pathlib import Path
from html import escape, unescape
from html.parser import HTMLParser
import os
import json
import posixpath
import re

from reportlab.lib import colors
from reportlab.lib.enums import TA_LEFT
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (
    SimpleDocTemplate, Paragraph, Spacer, Table, TableStyle, PageBreak,
)

ROOT = Path(__file__).resolve().parents[1]
VERSION = (ROOT / "docs/submission-version.txt").read_text().strip()
RELEASE = "https://github.com/dimapchik/mipt_survive_rpg/releases/tag/v" + VERSION
SOURCE = "https://github.com/dimapchik/mipt_survive_rpg/blob/v" + VERSION + "/"
MODEL_CHECKS = json.loads((ROOT / "docs/native-model-checks.json").read_text(encoding="utf-8"))["passed"]
UI_CHECKS = len((ROOT / "docs/native-tour-checks.txt").read_text(encoding="utf-8").splitlines())
OUT = ROOT / "output" / "pdf"
OUT.mkdir(parents=True, exist_ok=True)
INK = colors.HexColor("#203b3a")
GREEN = colors.HexColor("#3e6657")
PALE = colors.HexColor("#edf1e8")
RULE = colors.HexColor("#cbd6c8")
WIDTH, HEIGHT = A4


def fonts():
    win = Path(os.environ.get("WINDIR", "C:/Windows")) / "Fonts"
    if (win / "arial.ttf").exists():
        regular, bold, italic = win / "arial.ttf", win / "arialbd.ttf", win / "ariali.ttf"
    else:
        base = Path("/usr/share/fonts/truetype/dejavu")
        regular, bold, italic = base / "DejaVuSans.ttf", base / "DejaVuSans-Bold.ttf", base / "DejaVuSans-Oblique.ttf"
    for name, file in [("Body", regular), ("BodyBold", bold), ("BodyItalic", italic)]:
        if not file.exists():
            raise SystemExit(f"Required font is missing: {file}")
        pdfmetrics.registerFont(TTFont(name, str(file)))
    pdfmetrics.registerFontFamily("Body", normal="Body", bold="BodyBold", italic="BodyItalic", boldItalic="BodyBold")


fonts()
STYLES = {
    "body": ParagraphStyle("body", fontName="Body", fontSize=10.4, leading=14.5, textColor=INK, spaceAfter=8),
    "h1": ParagraphStyle("h1", fontName="BodyBold", fontSize=23, leading=28, textColor=INK, spaceAfter=18),
    "h2": ParagraphStyle("h2", fontName="BodyBold", fontSize=16, leading=20, textColor=GREEN, spaceAfter=14, keepWithNext=True),
    "h3": ParagraphStyle("h3", fontName="BodyBold", fontSize=11.5, leading=15, textColor=GREEN, spaceBefore=9, spaceAfter=7, keepWithNext=True),
    "cell": ParagraphStyle("cell", fontName="Body", fontSize=8.6, leading=11.7, textColor=INK),
    "small": ParagraphStyle("small", fontName="Body", fontSize=8.2, leading=11, textColor=INK, spaceAfter=5),
    "brief": ParagraphStyle("brief", fontName="Body", fontSize=9, leading=12.4, textColor=INK, spaceAfter=6),
    "briefhead": ParagraphStyle("briefhead", fontName="BodyBold", fontSize=11, leading=14, textColor=GREEN, spaceBefore=6, spaceAfter=6),
}


def normalize(text):
    return text.replace("—", "-").replace("–", "-").replace("‑", "-").replace("⌊", "целая часть(").replace("⌋", ")")


def inline(text):
    text = escape(normalize(text))
    def link(match):
        label, target = match.group(1), unescape(match.group(2))
        if not target.startswith(("http://", "https://")):
            target = SOURCE + posixpath.normpath("docs/" + target)
        return f'<a href="{escape(target, quote=True)}" color="#355f51">{label}</a>'
    text = re.sub(r"\[([^\]]+)\]\(([^)]+)\)", link, text)
    text = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", text)
    return re.sub(r"`([^`]+)`", r"<font name='Body'>\1</font>", text)


def p(text, style="body"):
    return Paragraph(inline(text), STYLES[style])


def page_chrome(canvas, doc):
    canvas.saveState()
    canvas.setStrokeColor(RULE)
    canvas.line(42, HEIGHT - 32, WIDTH - 42, HEIGHT - 32)
    canvas.setFont("Body", 7.5)
    canvas.setFillColor(GREEN)
    canvas.drawString(42, HEIGHT - 24, "МФТИ / Учебная неделя - Производственный пайплайн")
    canvas.drawString(42, 23, f"Unity {VERSION} | Материалы для сдачи | 14.12.2026")
    canvas.drawRightString(WIDTH - 42, 23, str(doc.page))
    canvas.restoreState()


def md_blocks(text):
    lines = text.splitlines()
    flow = []
    i = 0
    while i < len(lines):
        line = lines[i].strip()
        if not line:
            i += 1
            continue
        if line.startswith("```"):
            i += 1
            block = []
            while i < len(lines) and not lines[i].strip().startswith("```"):
                block.append(lines[i]); i += 1
            description = "Ввод → MiptGame → GameCommand → GameModel → Changed → UI / JSON. MiptContent задаёт данные модели; загружаемый JSON проходит валидацию."
            box = Table([[p(description, "small")]], colWidths=[WIDTH - 84])
            box.setStyle(TableStyle([("BACKGROUND", (0, 0), (-1, -1), PALE), ("BOX", (0, 0), (-1, -1), .5, RULE), ("TOPPADDING", (0, 0), (-1, -1), 10), ("BOTTOMPADDING", (0, 0), (-1, -1), 10)]))
            flow += [box, Spacer(1, 10)]
            i += 1
            continue
        if line.startswith("|"):
            rows = []
            while i < len(lines) and lines[i].strip().startswith("|"):
                cells = [c.strip() for c in lines[i].strip().strip("|").split("|")]
                if not all(re.fullmatch(r"[:\- ]+", c) for c in cells):
                    rows.append(cells)
                i += 1
            count = len(rows[0])
            weights = {3: [1.05, 2, 1.65], 4: [1.1, 1.7, 2.5, 1.1]}.get(count, [1] * count)
            if rows[0][0] == "Дисциплина": weights = [1.55, 1.65, 2.1, .7]
            if rows[0][0] == "Действие": weights = [1.6, 1.3, 2.5]
            if rows[0][0] == "Этап": weights = [1.35, 2.05, 1.5, 2.1]
            table = Table([[p(("**" + cell + "**") if j == 0 else cell, "cell") for cell in row] for j, row in enumerate(rows)], colWidths=[(WIDTH - 84) * w / sum(weights) for w in weights], repeatRows=1, hAlign="LEFT")
            table.setStyle(TableStyle([("VALIGN", (0, 0), (-1, -1), "TOP"), ("BACKGROUND", (0, 0), (-1, 0), PALE), ("ROWBACKGROUNDS", (0, 1), (-1, -1), [colors.white, colors.HexColor("#f6f8f3")]), ("LINEBELOW", (0, 0), (-1, 0), .5, GREEN), ("BOTTOMPADDING", (0, 0), (-1, -1), 7), ("TOPPADDING", (0, 0), (-1, -1), 7)]))
            flow += [table, Spacer(1, 11)]
            continue
        if line.startswith("### "):
            flow.append(p(line[4:], "h3")); i += 1; continue
        if line.startswith("## "):
            flow.append(p(line[3:], "h2")); i += 1; continue
        block = [line]
        i += 1
        while i < len(lines) and lines[i].strip() and not lines[i].startswith(("#", "|", "```")):
            block.append(lines[i].strip()); i += 1
        flow.append(p(" ".join(block)))
    return flow


def production():
    text = (ROOT / "docs/production-pipeline.md").read_text(encoding="utf-8-sig")
    sections = re.split(r"(?m)(?=^## \d+\.)", text)
    cover = [Spacer(1, 35), p("МФТИ / Учебная неделя", "h1"), p("Производственный пайплайн", "h2"), p(f"Индивидуальный RPG greybox. Unity {VERSION}. Редакция материалов для сдачи, 14 декабря 2026 года."), Spacer(1, 16)]
    cover += [p("Задача работы", "h3"), p("Перевести идею студенческого выживания в проверяемый прототип и показать путь от него к небольшому релизу: дизайн, разработка, контент, QA и коммуникация."), p("Статус", "h3"), p(f"Windows-сборка запускается: {MODEL_CHECKS} проверок модели и {UI_CHECKS} проверки интерфейса проходят. В версии {VERSION} есть четыре поручения NPC и сейвы v4. Независимый плейтест и устную защиту ещё предстоит провести; техническая проходимость не доказывает интерес."), Spacer(1, 14), p("Содержание", "h3")]
    for section in sections[1:]:
        cover.append(p(section.splitlines()[0][3:], "small"))
    cover += [Spacer(1, 15), p("[Исходное задание](https://docs.google.com/document/d/1JQ2fV9Ww45Z_2gdHnERClicrDWB0IHUpYOWCGilmDjA/edit)", "small"), p(f"[Комплект сдачи v{VERSION}]({RELEASE})", "small"), p("Источник идеи: [Phystech Life Simulator](https://github.com/dimapchik/phystech_life_simulator).", "small")]
    for section in sections[1:]:
        cover += [PageBreak()] + md_blocks(section)
    doc = SimpleDocTemplate(str(OUT / "production-pipeline.pdf"), pagesize=A4, rightMargin=42, leftMargin=42, topMargin=49, bottomMargin=42, title="МФТИ - Производственный пайплайн", author="dimapchik")
    doc.build(cover, onFirstPage=page_chrome, onLaterPages=page_chrome)


class BriefParser(HTMLParser):
    def __init__(self):
        super().__init__(); self.sections = []; self.current = None; self.tag = None; self.parts = []
    def handle_starttag(self, tag, attrs):
        if tag == "section":
            self.current = {"title": "", "body": []}
        if self.current is not None and tag in ("h2", "p", "li"):
            self.tag = tag; self.parts = []
    def handle_data(self, data):
        if self.current is not None and self.tag:
            self.parts.append(data)
    def handle_endtag(self, tag):
        if self.current is not None and tag == self.tag:
            value = "".join(self.parts).strip()
            if tag == "h2": self.current["title"] = value
            elif value: self.current["body"].append(("• " if tag == "li" else "") + value)
            self.tag = None
        if tag == "section" and self.current is not None:
            self.sections.append(self.current); self.current = None


def brief():
    parser = BriefParser(); parser.feed((ROOT / "docs/defense-brief.html").read_text(encoding="utf-8"))
    def section(index):
        item = parser.sections[index]
        return [p(item["title"], "briefhead")] + [p(t, "brief") for t in item["body"]]
    doc = SimpleDocTemplate(str(OUT / "defense-brief.pdf"), pagesize=A4, leftMargin=38, rightMargin=38, topMargin=31, bottomMargin=31, title="МФТИ - Лист защиты A4", author="dimapchik")
    story = [p(f"ЛИСТ ЗАЩИТЫ / {VERSION} / 14.12.2026", "small"), p("МФТИ / Учебная неделя", "h1"), p("RPG о студенческом выживании. Windows x64, Unity, клавиатура и мышь.", "brief")]
    story += section(0)
    # Pair related source sections for the printable one-page layout.
    for a, b in [(1, 2), (3, 4), (5, 6), (8, 9)]:
        table = Table([[section(a), section(b)]], colWidths=[(WIDTH-76)/2]*2)
        table.setStyle(TableStyle([("VALIGN",(0,0),(-1,-1),"TOP"),("LEFTPADDING",(0,0),(0,0),0),("RIGHTPADDING",(0,0),(0,0),12),("LEFTPADDING",(1,0),(1,0),12),("RIGHTPADDING",(1,0),(1,0),0),("TOPPADDING",(0,0),(-1,-1),0),("BOTTOMPADDING",(0,0),(-1,-1),3)]))
        story.append(table)
    story += section(7)
    story += [Spacer(1, 6), p(f"[Комплект сдачи v{VERSION}]({RELEASE})", "small"), p("Запуск короткого показа: кнопка «Короткое демо» в главном меню. Полная неделя доступна с понедельника.", "small")]
    doc.build(story)


if __name__ == "__main__":
    production(); brief()
    print("Created output/pdf/production-pipeline.pdf and output/pdf/defense-brief.pdf")
