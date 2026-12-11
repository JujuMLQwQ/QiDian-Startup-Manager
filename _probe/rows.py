
from PIL import Image
im = Image.open(r"H:\Core\自启动管理器\_probe\setup-v121.png").convert("RGB")
px = im.load()
for y in range(315, 400):
    mx = 0; cnt = 0
    for x in range(28, 575):
        r, g, b = px[x, y]
        v = max(r, g, b)
        mx = max(mx, v)
        if v > 60: cnt += 1
    print(y, "max", mx, "cnt", cnt)
