"""PROJETO: White Storm (fonte do usuário) com acentos e parênteses de verdade.

A fonte original tem as letras acentuadas iguais às sem acento (á = a), os acentos vazios e os parênteses
trocados por enfeites. Este script copia os acentos, a cedilha e os parênteses da Morris Roman (escala pelo
tamanho do em) e monta cada letra acentuada como composta: letra + acento centrado em cima (ou cedilha embaixo).

    python3 tools/fix_whitestorm.py ../LaxeLore/assets/fonts/WhiteStorm.otf ../LaxeLore/assets/fonts/MorrisRomanBlack.ttf ../LaxeLore/assets/fonts/WhiteStormPT.ttf
"""
import sys, unicodedata
from fontTools.ttLib import TTFont
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.pens.transformPen import TransformPen
from fontTools.ttLib.tables._g_l_y_f import Glyph, GlyphComponent

ws_path, mr_path, out_path = sys.argv[1:4]
ws, mr = TTFont(ws_path), TTFont(mr_path)
k = ws["head"].unitsPerEm / mr["head"].unitsPerEm
wg, mg = ws["glyf"], mr["glyf"]
wgs, mgs = ws.getGlyphSet(), mr.getGlyphSet()
wcmap, mcmap = ws.getBestCmap(), mr.getBestCmap()

def copy_from_morris(mname, wname, extra_scale=1.0, dy=0):
    pen = TTGlyphPen(None)
    mgs[mname].draw(TransformPen(pen, (k * extra_scale, 0, 0, k * extra_scale, 0, dy)))
    g = pen.glyph()
    wg[wname] = g
    if wname not in ws.getGlyphOrder():
        ws.setGlyphOrder(ws.getGlyphOrder() + [wname])
    adv = int(mr["hmtx"][mname][0] * k * extra_scale)
    g.recalcBounds(wg)
    ws["hmtx"][wname] = (adv, getattr(g, "xMin", 0))

# acentos (nomes próprios para não mexer nos glifos ^ ~ ASCII)
ACC = {"́": "acute", "̀": "grave", "̂": "circumflex", "̃": "tilde", "̈": "dieresis", "̧": "cedilla"}
for mark, mname in ACC.items():
    copy_from_morris(mname, mname + ".pt", 1.15)
for ch in "()[]":
    copy_from_morris(mcmap[ord(ch)], wcmap[ord(ch)])

def empty(name):
    g = wg[name]
    return g.numberOfContours == 0 or (g.numberOfContours > 0 and not hasattr(g, "coordinates"))

# símbolos que a White Storm deixou vazios (travessão, aspas curvas, reticências…): vêm da Morris Roman
filled = []
for cp in list(range(0x21, 0x7F)) + list(range(0xA1, 0x100)) + [0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2026, 0x2022, 0x00B7]:
    ch = chr(cp)
    if unicodedata.decomposition(ch) and not unicodedata.decomposition(ch).startswith("<"):
        continue   # letras acentuadas: montadas abaixo
    if cp not in mcmap:
        continue
    if cp in wcmap and not empty(wcmap[cp]):
        continue
    name = wcmap.get(cp) or ("uni%04X" % cp)
    copy_from_morris(mcmap[cp], name)
    if cp not in wcmap:
        for t in ws["cmap"].tables:
            if t.isUnicode(): t.cmap[cp] = name
    filled.append(ch)
print("vindos da Morris:", "".join(filled))

def bounds(name):
    g = wg[name]
    g.recalcBounds(wg)
    return (getattr(g, "xMin", 0), getattr(g, "yMin", 0), getattr(g, "xMax", 0), getattr(g, "yMax", 0))

made = 0
for cp, gname in list(wcmap.items()):
    ch = chr(cp)
    dec = unicodedata.decomposition(ch).split()
    if len(dec) != 2 or dec[0].startswith("<"):
        continue
    base_ch, mark = chr(int(dec[0], 16)), chr(int(dec[1], 16))
    if mark not in ACC or ord(base_ch) not in wcmap:
        continue
    base = wcmap[ord(base_ch)]
    if base_ch == "i" and 0x131 in wcmap and not empty(wcmap[0x131]):
        base = wcmap[0x131]             # i sem pingo, se a fonte tiver
    acc = ACC[mark] + ".pt"
    bx0, by0, bx1, by1 = bounds(base)
    ax0, ay0, ax1, ay1 = bounds(acc)
    adv = ws["hmtx"][base][0]
    dx = int((bx0 + bx1) / 2 - (ax0 + ax1) / 2)
    if mark == "̧":
        dy = int(-ay1 + 40)                    # cedilha encostada embaixo da letra
    else:
        top = by1 if base_ch.isupper() or base_ch in "bdfhklt" else max(by1, int(ws["OS/2"].sxHeight or by1))
        dy = int(top + 40 - ay0)
    g = Glyph()
    g.numberOfContours = -1
    c1 = GlyphComponent(); c1.glyphName = base; c1.x = 0; c1.y = 0; c1.flags = 0x4
    c2 = GlyphComponent(); c2.glyphName = acc; c2.x = dx; c2.y = dy; c2.flags = 0
    g.components = [c1, c2]
    wg[gname] = g
    ws["hmtx"][gname] = (adv, ws["hmtx"][base][1])
    made += 1

ws["name"].setName("White Storm PT", 1, 3, 1, 0x409)
ws["name"].setName("White Storm PT", 4, 3, 1, 0x409)
ws.save(out_path)
print(f"{made} letras acentuadas montadas; parênteses e colchetes da Morris Roman")
