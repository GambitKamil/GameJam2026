# python sheet.py out.png img1 img2 ... : side-by-side strip, scaled to common height
import sys
from PIL import Image
out, paths = sys.argv[1], sys.argv[2:]
ims = [Image.open(p).convert("RGB") for p in paths]
h = min(i.height for i in ims)
ims = [i.resize((int(i.width * h / i.height), h)) for i in ims]
W = sum(i.width for i in ims)
s = Image.new("RGB", (W, h))
x = 0
for i in ims:
    s.paste(i, (x, 0)); x += i.width
s.save(out)
