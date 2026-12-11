from PIL import Image
im = Image.open('_probe/page_trayreal.png').convert('RGB')
c = im.crop((1140,55,1300,340)); c = c.resize((c.width*3, c.height*3), Image.NEAREST); c.save('_probe/tray_light_edge.png')
def hx(p): return '%02x%02x%02x' % p
for y in (120,200,260):
    print('y%d x1160..1186:' % y, ' '.join(hx(im.getpixel((x,y))) for x in range(1160,1187,1)))
print('saved', c.size)
