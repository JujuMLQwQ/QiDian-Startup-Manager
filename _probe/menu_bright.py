from PIL import Image
im = Image.open("H:/Core/自启动管理器/_probe/page_tray.png").convert("RGB")
rows = {"open":312,"rescan":345,"auto":377,"admin":411,"settings":437,"log":469,"quit":502}
for k,y in rows.items():
    crop = im.crop((250, y-7, 400, y+7))
    px = list(crop.getdata())
    top = sorted(px, key=lambda p: sum(p))[-3:]
    print(k, y, top)
