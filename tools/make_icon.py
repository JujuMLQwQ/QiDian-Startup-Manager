# -*- coding: utf-8 -*-
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter

S = 1024
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# 渐变色块（紫 -> 蓝）
grad = Image.new("RGBA", (S, S))
gd = ImageDraw.Draw(grad)
c1 = (124, 107, 255)
c2 = (79, 156, 255)
for y in range(S):
    t = y / float(S - 1)
    r = int(c1[0] + (c2[0] - c1[0]) * t)
    g = int(c1[1] + (c2[1] - c1[1]) * t)
    b = int(c1[2] + (c2[2] - c1[2]) * t)
    gd.line([(0, y), (S, y)], fill=(r, g, b, 255))

mask = Image.new("L", (S, S), 0)
md = ImageDraw.Draw(mask)
md.rounded_rectangle([0, 0, S - 1, S - 1], radius=int(S * 0.235), fill=255)
img.paste(grad, (0, 0), mask)

# 顶部高光
hl = Image.new("RGBA", (S, S), (0, 0, 0, 0))
hd = ImageDraw.Draw(hl)
hd.rounded_rectangle([0, 0, S - 1, int(S * 0.5)], radius=int(S * 0.235), fill=(255, 255, 255, 26))
img = Image.alpha_composite(img, Image.composite(hl, Image.new("RGBA", (S, S), (0, 0, 0, 0)), mask))

# 中央 "启" 字
d = ImageDraw.Draw(img)
font = None
for path in [r"C:\Windows\Fonts\msyhbd.ttc", r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf"]:
    if os.path.exists(path):
        try:
            font = ImageFont.truetype(path, int(S * 0.50))
            break
        except Exception:
            pass
text = "启"
if font is not None:
    cx, cy = S / 2.0, S / 2.0 + S * 0.012
    sh = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh)
    sd.text((cx, cy + S * 0.018), text, font=font, fill=(26, 18, 78, 130), anchor="mm")
    sh = sh.filter(ImageFilter.GaussianBlur(S * 0.012))
    img = Image.alpha_composite(img, sh)
    img.paste(img, (0, 0))
    d = ImageDraw.Draw(img)
    d.text((cx, cy), text, font=font, fill=(255, 255, 255, 255), anchor="mm")

out = r"H:\Core\自启动管理器\build"
if not os.path.isdir(out):
    os.makedirs(out)
img.save(os.path.join(out, "icon.png"))
sizes = [(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (24, 24), (16, 16)]
img.save(os.path.join(out, "icon.ico"), format="ICO", sizes=sizes)

# 预览条：不同尺寸放在深色底上
strip = Image.new("RGBA", (700, 300), (14, 16, 21, 255))
x = 20
for sz in [256, 128, 64, 48, 32, 16]:
    im = img.resize((sz, sz), Image.LANCZOS)
    y = 150 - sz // 2
    strip.alpha_composite(im, (x, y))
    x += sz + 18
strip.save(os.path.join(out, "icon_preview.png"))
print("OK", os.path.getsize(os.path.join(out, "icon.ico")))
