from PIL import Image
im = Image.open('_probe/page_trayreal.png').convert('RGB')
def zoom(box, name, k=4):
    c = im.crop(box); c = c.resize((c.width*k, c.height*k), Image.NEAREST); c.save('_probe/'+name)
    print(name, c.size)
zoom((368,320,398,560), 'zoom_right.png', 3)
zoom((236,540,392,580), 'zoom_bottom.png', 3)
zoom((224,304,254,334), 'zoom_tl.png', 6)
