from PIL import Image
im = Image.open('_probe/page_tray.png').convert('RGB')
def dark(x, y):
    return sum(im.getpixel((x, y))) / 3 < 140
for y in (337, 407, 437):
    xs = [x for x in range(230, 300) if dark(x, y)]
    print(y, xs[:14])
