from PIL import Image
im = Image.open('_probe/page_trayreal.png').convert('RGB')
def hx(p): return '%02x%02x%02x' % p
print('right edge, y=400  x=372..400:')
print(' ', ' '.join(hx(im.getpixel((x,400))) for x in range(372,401)))
print('right edge, y=520  x=372..400:')
print(' ', ' '.join(hx(im.getpixel((x,520))) for x in range(372,401)))
print('bottom edge, x=300 y=548..576:')
for y in range(548,577,2):
    print('  y%d' % y, ' '.join(hx(im.getpixel((x,y))) for x in range(292,320,4)))
print('top edge, x=250 y=300..322:')
for y in range(300,323,2):
    print('  y%d' % y, ' '.join(hx(im.getpixel((x,y))) for x in range(244,272,4)))
print('left edge, y=430 x=224..252:')
print(' ', ' '.join(hx(im.getpixel((x,430))) for x in range(224,253)))
