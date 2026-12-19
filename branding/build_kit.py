"""Builds the CleanDroid logo masters (mark, small-size cut, lockups) as clean path-only SVGs.

Usage: python build_kit.py <out-dir> <Inter-4.1.zip>
Needs fontTools (pip install fonttools) and the Inter 4.1 release zip (github.com/rsms/inter/releases).
"""
import io
import math
import os
import re
import sys
import zipfile

from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
from fontTools.ttLib import TTFont

out, inter_zip = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)

BLUE = '#3435FF'   # accent, light theme
LIGHT = '#7F80FF'  # accent, dark theme
INK = '#17171A'
PAPER = '#F2F2F5'


def f(v):
    return f'{v:.2f}'.rstrip('0').rstrip('.')


def rounded_polygon(points):
    """Closed polygon with a fillet radius per vertex: [(x, y, r), …] in visually clockwise order (all corners convex)."""
    n = len(points)
    segs = []
    for i, (px, py, r) in enumerate(points):
        ax, ay, _ = points[i - 1]
        bx, by, _ = points[(i + 1) % n]
        ux, uy = ax - px, ay - py
        vx, vy = bx - px, by - py
        lu, lv = math.hypot(ux, uy), math.hypot(vx, vy)
        ux, uy, vx, vy = ux / lu, uy / lu, vx / lv, vy / lv
        theta = math.acos(max(-1.0, min(1.0, ux * vx + uy * vy)))
        t = r / math.tan(theta / 2) if r else 0
        segs.append(((px + ux * t, py + uy * t), (px + vx * t, py + vy * t), r))
    d = f'M{f(segs[0][1][0])},{f(segs[0][1][1])}'
    for (inp, outp, r) in segs[1:] + segs[:1]:
        d += f'L{f(inp[0])},{f(inp[1])}'
        if r:
            d += f'A{f(r)},{f(r)} 0 0 1 {f(outp[0])},{f(outp[1])}'
    return d + 'Z'


def clean_cut(size, tile_r, cut, cut_r, gap):
    """
    An app tile (size × size, corner radius tile_r) cut at 45° through its top-right corner. `cut` is how far the cut
    reaches along the top and right edge from that corner; the corner piece moves `gap` units out along the cut's
    normal. Returns the path, centred on the 256 canvas (bounding box centre), and the tile's box (left, top, size).
    """
    x0 = y0 = 0.0
    x1 = y1 = float(size)
    body = rounded_polygon([(x0, y0, tile_r), (x1 - cut, y0, cut_r), (x1, y0 + cut, cut_r), (x1, y1, tile_r), (x0, y1, tile_r)])
    off = gap / math.sqrt(2)
    piece = rounded_polygon([(x1 - cut + off, y0 - off, cut_r), (x1 + off, y0 - off, tile_r), (x1 + off, y0 + cut - off, cut_r)])
    # Centre the bounding box (tile plus the moved-out piece) on the canvas.
    w, h = size + off, size + off
    dx, dy = (256 - w) / 2, (256 - h) / 2 + off
    shift = lambda d: re.sub(r'([ML])(-?[\d.]+),(-?[\d.]+)', lambda m: f'{m.group(1)}{f(float(m.group(2)) + dx)},{f(float(m.group(3)) + dy)}', d)
    shift_arc = lambda d: re.sub(r'(A[\d.]+,[\d.]+ 0 0 1 )(-?[\d.]+),(-?[\d.]+)', lambda m: f'{m.group(1)}{f(float(m.group(2)) + dx)},{f(float(m.group(3)) + dy)}', d)
    return shift_arc(shift(body)) + shift_arc(shift(piece)), (dx, dy, size)


# Mark: 196 tile, the cut takes 58 % of the edge, 16-unit gap (1 px at 16 px still reads from the small cut).
MARK, (TILE_X, TILE_Y, TILE) = clean_cut(size=196, tile_r=54, cut=114, cut_r=10, gap=18)
# Small-size cut for 16-24 px: bigger piece and a 2 px gap at 16 px, so the cut survives the taskbar.
SMALL, _ = clean_cut(size=200, tile_r=48, cut=124, cut_r=6, gap=30)


def svg(path_d, fill, w=256, h=256, title='CleanDroid'):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" role="img" aria-label="{title}">'
            f'<title>{title}</title><path fill="{fill}" d="{path_d}"/></svg>\n')


def write(name, text):
    open(os.path.join(out, name), 'w', encoding='utf-8', newline='\n').write(text)


write('mark.svg', svg(MARK, BLUE))
write('mark-dark.svg', svg(MARK, LIGHT))
write('mark-black.svg', svg(MARK, '#000'))
write('mark-white.svg', svg(MARK, '#FFF'))
write('mark-small.svg', svg(SMALL, BLUE))
write('mark-small-black.svg', svg(SMALL, '#000'))

# --- Wordmark from Inter Display SemiBold (OFL-1.1), converted to outlines.
z = zipfile.ZipFile(inter_zip)
font = TTFont(io.BytesIO(z.read('extras/ttf/InterDisplay-SemiBold.ttf')))
upm = font['head'].unitsPerEm
cap = font['OS/2'].sCapHeight
gs = font.getGlyphSet()
cmap = font.getBestCmap()
hmtx = font['hmtx']
TRACK = -0.01  # slight negative tracking for display size, in em


def text_path(text, x, baseline, size):
    s = size / upm
    pen_x = 0.0
    parts = []
    for ch in text:
        g = cmap[ord(ch)]
        sp = SVGPathPen(gs)
        gs[g].draw(TransformPen(sp, (s, 0, 0, -s, x + pen_x * s, baseline)))
        parts.append(sp.getCommands())
        pen_x += hmtx[g][0] + TRACK * upm
    return ' '.join(parts), (pen_x - TRACK * upm) * s


def round_cmds(d):
    return re.sub(r'-?\d+\.\d+', lambda m: f'{float(m.group()):.2f}'.rstrip('0').rstrip('.'), d)


# Horizontal lockup: mark 256 high; cap height = 40 % of the mark, centred on the tile's centre line.
mark_right = 256 - TILE_X  # the mark's bounding box is centred, so its right edge mirrors the tile's left
gap = 48
size = 0.40 * 256 * upm / cap
baseline = TILE_Y + TILE / 2 + 0.40 * 256 / 2  # cap block centred on the tile, not on the moved-out piece
word, width = text_path('CleanDroid', mark_right + gap, baseline, size)
total_w = int(mark_right + gap + width + 30)
lock = (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {total_w} 256" role="img" aria-label="CleanDroid">'
        f'<title>CleanDroid</title><path fill="{{mark}}" d="{MARK}"/>'
        f'<path fill="{{text}}" d="{round_cmds(word)}"/></svg>\n')
write('lockup-horizontal.svg', lock.format(mark=BLUE, text=INK))
write('lockup-horizontal-dark.svg', lock.format(mark=LIGHT, text=PAPER))
write('lockup-horizontal-black.svg', lock.format(mark='#000', text='#000'))
write('lockup-horizontal-white.svg', lock.format(mark='#FFF', text='#FFF'))

# Stacked lockup: mark on top, wordmark centred below.
s_size = 0.22 * 256 * upm / cap
s_word, s_width = text_path('CleanDroid', 0, 0, s_size)
W = int(max(256, s_width) + 64)
mx = (W - 256) / 2
tx = (W - s_width) / 2
H = 256 + 36 + int(0.22 * 256) + 32
stack = (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" role="img" aria-label="CleanDroid">'
         f'<title>CleanDroid</title><g transform="translate({mx:.2f},0)"><path fill="{{mark}}" d="{MARK}"/></g>'
         f'<g transform="translate({tx:.2f},{256 + 36 + 0.22 * 256:.2f})"><path fill="{{text}}" d="{round_cmds(s_word)}"/></g></svg>\n')
write('lockup-stacked.svg', stack.format(mark=BLUE, text=INK))
write('lockup-stacked-black.svg', stack.format(mark='#000', text='#000'))
print('written to', out, '| horizontal width', total_w)
print('LogoMark:', MARK)
