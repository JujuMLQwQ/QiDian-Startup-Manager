from PIL import Image
im = Image.open('_probe/page_tray.png').convert('RGB')
w,h = im.size
print('size', w, h)
for y in (330, 450, 560):
    row = [im.getpixel((x,y)) for x in range(280, 340)]
    print('y', y, 'x280-339:', ' '.join('%02x%02x%02x' % p for p in row))
for x in (300, 250):
    col = [im.getpixel((x,y)) for y in range(540, 600)]
    print('x', x, 'y540-599:', ' '.join('%02x%02x%02x' % p for p in col))
