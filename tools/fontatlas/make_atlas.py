#!/usr/bin/env python3
"""Erzeugt den Glyphen-Atlas der modernen Oberflaeche (src/OpenHolidayIsland.Core/Ui/Modern/uifont.bin).

Quelle: Source Sans 3 (SIL Open Font License 1.1, siehe FONT-LICENSE.md neben der Ausgabe).
Aufruf: make_atlas.py ORDNER_MIT_OTF AUSGABE
Jeder Schnitt wird in den Vergroesserungen der Oberflaechengroessen abgelegt (ViewScaling.Steps bis 3;
groessere sind ganze Vielfache davon), damit die Schrift in der echten Fensteraufloesung gezeichnet wird.
Format (gzip): "OHF3", u8 Anzahl Vergroesserungen, u8 Anzahl Schnitte, je Vergroesserung u16 Prozent;
dann je Vergroesserung und Schnitt
u16 Zeilenhoehe, u16 Anzahl Glyphen; je Glyphe u16 Zeichen, u16 Vorschub*64, i16 links, i16 oben
(ab Zeilenoberkante), u16 Breite, u16 Hoehe, Deckungswerte.
"""
import gzip
import struct
import sys

from PIL import Image, ImageDraw, ImageFont

FACES = [("Regular", 13), ("Regular", 15), ("Semibold", 15), ("Semibold", 21), ("Semibold", 40)]
SCALES = [1, 1.25, 1.5, 1.75, 2, 2.5, 3]

chars = sorted({bytes([b]).decode("cp1252", errors="ignore") for b in range(32, 256)} - {"", "\x7f"}
               | set("−‹›·•×–"))
CREDITS = "\ue000"  # Zeichen der Holiday-Credits: H mit zwei Querstrichen (wie beim Euro)


def credits_glyph(font):
    """H mit zwei Querstrichen statt einem, die wie der Strich im Dollarzeichen auf beiden Seiten durchgehen."""
    def ink(ch):
        size = int(font.size * 2)
        image = Image.new("L", (size * 2, size * 2), 0)
        ImageDraw.Draw(image).text((size // 2, size * 3 // 2), ch, font=font, fill=255, anchor="ls")
        box = image.getbbox()
        weight = sum(image.crop(box).crop((0, 0, box[2] - box[0], 1)).tobytes()) / 255
        return box[0] - size // 2, box[1] - size * 3 // 2, box[2] - box[0], box[3] - box[1], weight

    left, top, h_width, height, _ = ink("H")
    stem = ink("I")[4]  # gedeckte Breite einer Zeile = Strichstaerke
    over = max(1, round(stem * 0.75))  # kurz, sonst liest sich das Zeichen als Raute
    bar = max(1, round(stem * 0.6))  # ganze Zeilen, sonst verschwimmen die Striche klein
    gap = max(1, round(height * 0.28) - bar)  # enger als die Schenkel darueber, sonst liest es sich als Raute
    first = (height - 2 * bar - gap) // 2
    inner = h_width + max(0, round(stem * 0.5))  # etwas breiter als das H
    width = inner + 2 * over
    q = 8  # ueberabgetastet fuer weiche Kanten
    image = Image.new("L", (width * q, height * q), 0)
    draw = ImageDraw.Draw(image)

    def box(x0, y0, x1, y1):
        draw.rectangle((round(x0 * q), round(y0 * q), round(x1 * q) - 1, round(y1 * q) - 1), fill=255)

    box(over, 0, over + stem, height)
    box(width - over - stem, 0, width - over, height)
    for y in (first, first + bar + gap):
        box(0, y, width, y + bar)
    advance = font.getlength("H") + 2 * over + (inner - h_width)
    return left, top, width, height, image.resize((width, height), Image.BOX).tobytes(), advance


out = bytearray(b"OHF3" + bytes([len(SCALES), len(FACES)]))
for scale in SCALES:
    out += struct.pack("<H", round(scale * 100))
for scale in SCALES:
    for style, size in FACES:
        font = ImageFont.truetype(f"{sys.argv[1]}/SourceSans3-{style}.otf", size * scale)
        ascent, descent = font.getmetrics()
        out += struct.pack("<HH", ascent + descent, len(chars) + 1)
        for ch in chars:
            left, top, right, bottom = font.getbbox(ch, anchor="ls")
            width, height = max(0, right - left), max(0, bottom - top)
            pixels = b""
            if width and height:
                image = Image.new("L", (width, height), 0)
                ImageDraw.Draw(image).text((-left, -top), ch, font=font, fill=255, anchor="ls")
                pixels = image.tobytes()
            advance = round(font.getlength(ch) * 64)
            out += struct.pack("<HHhhHH", ord(ch), advance, left, ascent + top, width, height) + pixels
        left, top, width, height, pixels, advance = credits_glyph(font)
        out += struct.pack("<HHhhHH", ord(CREDITS), round(advance * 64), left, ascent + top, width, height) + pixels
with open(sys.argv[2], "wb") as f:
    f.write(gzip.compress(bytes(out), 9, mtime=0))
print(len(chars), "glyphs per face,", len(out), "bytes uncompressed")
