from PIL import Image
im = Image.open('_probe/page_tray.png').convert('RGB')
x0, y0, x1, y1 = 230, 310, 400, 578
rows = []
for y in range(y0, y1):
    xs = [x for x in range(x0 + 6, x1 - 6) if sum(im.getpixel((x, y))) / 3 < 140]
    if xs:
        rows.append((y, min(xs) - x0))
# 合并连续行成文本行
lines = []
cur = None
for y, m in rows:
    if cur and y - cur[1] <= 2:
        cur = (min(cur[0], m), y, cur[2] + 1)
    else:
        if cur: lines.append(cur)
        cur = (m, y, 1)
if cur: lines.append(cur)
for m, y, n in lines:
    print("y=%d left=%d h=%d" % (y, m, n))
