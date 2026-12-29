"""Render this demand's Markdown as a searchable, bookmarked PDF.

Run with the bundled Python runtime. No dependency installation or DB access.
"""
from __future__ import annotations

import argparse
import html
import re
from pathlib import Path

from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle, getSampleStyleSheet
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (
    PageBreak, Paragraph, Preformatted,
    SimpleDocTemplate, Spacer, Table, TableStyle,
)

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "docs/prompts/correcoes-sqlserver-dbt-core-1.8.9.md"
OUTPUT = ROOT / "output/pdf/DataBuildra_Prompts_Correcoes_SQLServer_dbt_1.8.9_1.8.7.pdf"
NAVY = colors.HexColor("#153449")
TEAL = colors.HexColor("#007F82")
INK = colors.HexColor("#243644")
MUTED = colors.HexColor("#5C6F7C")
PALE = colors.HexColor("#F1F6F8")


def fonts(font_dir: Path) -> None:
    for name, file in (("Body", "arial.ttf"), ("BodyBold", "arialbd.ttf"),
                       ("BodyItalic", "ariali.ttf"), ("Mono", "consola.ttf")):
        pdfmetrics.registerFont(TTFont(name, str(font_dir / file)))
    pdfmetrics.registerFontFamily("Body", normal="Body", bold="BodyBold", italic="BodyItalic")


def inline(text: str) -> str:
    tokens: list[str] = []

    def preserve(value: str) -> str:
        tokens.append(value)
        return f"TOKEN{len(tokens) - 1}ENDTOKEN"

    text = re.sub(r"`([^`]+)`", lambda m: preserve(
        '<font name="Mono" size="8.5">' + html.escape(m[1]) + "</font>"), text)
    text = re.sub(r"\[([^\]]+)\]\((https?://[^)]+)\)", lambda m: preserve(
        f'<link href="{html.escape(m[2], quote=True)}" color="#007F82"><u>{html.escape(m[1])}</u></link>'), text)
    text = html.escape(text)
    text = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", text)
    for i, value in enumerate(tokens):
        text = text.replace(f"TOKEN{i}ENDTOKEN", value)
    return text


class Document(SimpleDocTemplate):
    def afterFlowable(self, flowable):
        if isinstance(flowable, Paragraph) and flowable.style.name in ("DocTitle", "Section"):
            title = flowable.getPlainText()
            key = f"section-{self.seq.nextf('section')}"
            self.canv.bookmarkPage(key)
            self.canv.addOutlineEntry(title, key, level=0)


def page_chrome(canvas, doc):
    canvas.saveState()
    width, height = A4
    canvas.setFillColor(TEAL)
    canvas.rect(18 * mm, height - 16 * mm, width - 36 * mm, 1.2 * mm, fill=1, stroke=0)
    canvas.setFillColor(MUTED)
    canvas.setFont("BodyBold", 7.2)
    canvas.drawString(18 * mm, height - 21 * mm, "DATABUILDRA / SQL SERVER")
    canvas.setFont("Body", 7.2)
    canvas.drawRightString(width - 18 * mm, height - 21 * mm, "CORE 1.8.9 + ADAPTER 1.8.7")
    canvas.setStrokeColor(colors.HexColor("#D8E2E7"))
    canvas.line(18 * mm, 15 * mm, width - 18 * mm, 15 * mm)
    canvas.setFillColor(MUTED)
    canvas.setFont("Body", 7.4)
    canvas.drawString(18 * mm, 10.5 * mm, "Prompts de correção e validação | 29/12/2026 | v1.0")
    canvas.drawRightString(width - 18 * mm, 10.5 * mm, str(doc.page))
    canvas.restoreState()


def create(source: Path, output: Path):
    styles = getSampleStyleSheet()
    body = ParagraphStyle("Text", fontName="Body", fontSize=10, leading=14,
                          textColor=INK, spaceAfter=7, splitLongWords=1,
                          allowWidows=0, allowOrphans=0)
    styles.add(body)
    styles.add(ParagraphStyle("DocTitle", parent=body, fontName="BodyBold", fontSize=28,
                              leading=32, textColor=NAVY, spaceBefore=15, spaceAfter=15,
                              keepWithNext=True))
    styles.add(ParagraphStyle("Section", parent=body, fontName="BodyBold", fontSize=18,
                              leading=23, textColor=NAVY, spaceAfter=12, keepWithNext=True))
    styles.add(ParagraphStyle("Subsection", parent=body, fontName="BodyBold", fontSize=11,
                              leading=15, textColor=TEAL, spaceBefore=8, spaceAfter=5,
                              keepWithNext=True))
    styles.add(ParagraphStyle("Quote", parent=body, fontSize=10, leading=14.5,
                              leftIndent=9, rightIndent=9, borderPadding=9,
                              backColor=PALE, borderColor=colors.HexColor("#CEDDE4"),
                              borderWidth=.6, spaceBefore=5, spaceAfter=12))
    styles.add(ParagraphStyle("ListItem", parent=body, leftIndent=14, firstLineIndent=-11,
                              spaceAfter=5))
    styles.add(ParagraphStyle("Cell", parent=body, fontSize=9, leading=12,
                              spaceAfter=0, allowWidows=1, allowOrphans=1))
    styles.add(ParagraphStyle("CellHead", parent=styles["Cell"], fontName="BodyBold",
                              textColor=colors.white))
    styles.add(ParagraphStyle("MonoCode", fontName="Mono", fontSize=8.1, leading=11.2,
                              leftIndent=7, rightIndent=7, backColor=PALE,
                              borderPadding=7, spaceBefore=5, spaceAfter=10))
    lines = source.read_text(encoding="utf-8").splitlines()
    story = []
    index = 0
    content_width = A4[0] - 36 * mm
    while index < len(lines):
        line = lines[index].strip()
        index += 1
        if not line:
            continue
        if line == "---":
            story.append(PageBreak())
            continue
        if line.startswith("```"):
            code = []
            while index < len(lines) and not lines[index].startswith("```"):
                code.append(lines[index])
                index += 1
            index += 1
            for code_line in code:
                if pdfmetrics.stringWidth(code_line, "Mono", 8.1) > content_width - 28:
                    raise ValueError(f"Code line is too wide: {code_line}")
            story.append(Preformatted("\n".join(code), styles["MonoCode"]))
            continue
        if line.startswith("|"):
            rows = [line]
            while index < len(lines) and lines[index].strip().startswith("|"):
                rows.append(lines[index].strip())
                index += 1
            cells = []
            for row in rows:
                values = [value.strip() for value in row.strip("|").split("|")]
                if all(re.fullmatch(r":?-+:?", value) for value in values):
                    continue
                style = styles["CellHead"] if not cells else styles["Cell"]
                cells.append([Paragraph(inline(value), style) for value in values])
            first_width = .35 if "Arquivo relativo" in rows[0] else .26
            table = Table(cells, colWidths=[content_width * first_width,
                                           content_width * (1 - first_width)],
                          repeatRows=1, hAlign="LEFT")
            table.setStyle(TableStyle([
                ("BACKGROUND", (0, 0), (-1, 0), NAVY),
                ("ROWBACKGROUNDS", (0, 1), (-1, -1), [colors.white, PALE]),
                ("VALIGN", (0, 0), (-1, -1), "TOP"),
                ("LEFTPADDING", (0, 0), (-1, -1), 8),
                ("RIGHTPADDING", (0, 0), (-1, -1), 8),
                ("TOPPADDING", (0, 0), (-1, -1), 6),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 6),
                ("LINEBELOW", (0, 0), (-1, -1), .3, colors.HexColor("#D8E2E7")),
            ]))
            story.extend([table, Spacer(1, 9)])
            continue
        if line.startswith("### "):
            story.append(Paragraph(inline(line[4:]), styles["Subsection"]))
        elif line.startswith("## "):
            story.append(Paragraph(inline(line[3:]), styles["Section"]))
        elif line.startswith("# "):
            story.append(Paragraph(inline(line[2:]), styles["DocTitle"]))
        elif line.startswith("> "):
            story.append(Paragraph(inline(line[2:]), styles["Quote"]))
        elif line.startswith("- "):
            story.append(Paragraph("- " + inline(line[2:]), styles["ListItem"]))
        elif re.match(r"\d+\. ", line):
            story.append(Paragraph(inline(line), styles["ListItem"]))
        else:
            story.append(Paragraph(inline(line), body))
    output.parent.mkdir(parents=True, exist_ok=True)
    Document(str(output), pagesize=A4, leftMargin=18 * mm, rightMargin=18 * mm,
             topMargin=28 * mm, bottomMargin=21 * mm,
             title="DataBuildra - Prompts de correção SQL Server - dbt Core 1.8.9 / dbt-sqlserver 1.8.7",
             author="DataBuildra", subject="Plano de correções e evidências para execução em outro chat",
             pageCompression=1).build(story, onFirstPage=page_chrome, onLaterPages=page_chrome)
    print(output)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--font-dir", type=Path, default=Path("C:/Windows/Fonts"))
    parser.add_argument("--source", type=Path, default=SOURCE)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    fonts(args.font_dir)
    create(args.source, args.output)
