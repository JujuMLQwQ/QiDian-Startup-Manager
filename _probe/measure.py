
import io, sys
from PIL import Image

def scan(path, x0, x1):
    im = Image.open(path).convert("RGB")
    w, h = im.size
    px = im.load()
    rows = []
    for y in range(h):
        cnt = 0
        for x in range(x0, min(x1, w)):
            r, g, b = px[x, y]
            if r + g + b > 90:  # brighter than bg (#0E1015 ~ 0x33)
                cnt += 1
        if cnt > 0:
            rows.append((y, cnt))
    # group into bands
    bands = []
    for y, c in rows:
        if bands and y - bands[-1][1] <= 2:
            bands[-1] = (bands[-1][0], y, max(bands[-1][2], c))
        else:
            bands.append((y, y, c))
    return im.size, bands

for p in ["setup-v121.png", "uninst-v121.png", "setup-progress.png"]:
    size, bands = scan(r"H:\Core\自启动管理器\_probe" + "\\" + p, 30, 575)
    print("==", p, size)
    for b in bands:
        print("   rows %3d-%3d" % (b[0], b[1]))

# horizontal extents for the install shot
im = Image.open(r"H:\Core\自启动管理器\_probe\setup-v121.png").convert("RGB")
px = im.load()
minx, maxx = 9999, -1
for y in range(46, im.size[1] - 68):
    for x in range(im.size[0]):
        r, g, b = px[x, y]
        if r + g + b > 90:
            minx = min(minx, x); maxx = max(maxx, x)
print("content x-range", minx, maxx, "left", minx, "right", im.size[0] - 1 - maxx)
