# -*- coding: utf-8 -*-
"""把多张渲染图拼成一张对照图（带标签）。"""
import os
import sys
from PIL import Image, ImageDraw

out = sys.argv[1]
items = []
for a in sys.argv[2:]:
    name, path = a.split("=", 1)
    items.append((name, path))

imgs = [(n, Image.open(p).convert("RGB")) for n, p in items if os.path.exists(p)]
if not imgs:
    raise SystemExit("no images")
h = max(im.height for _, im in imgs)
w = sum(im.width for _, im in imgs)
sheet = Image.new("RGB", (w, h + 28), (26, 28, 34))
d = ImageDraw.Draw(sheet)
x = 0
for n, im in imgs:
    sheet.paste(im, (x, 28))
    d.text((x + 8, 8), n, fill=(230, 230, 235))
    x += im.width
sheet.save(out)
print("SHEET", out, sheet.size)
