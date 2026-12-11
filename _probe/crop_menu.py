from PIL import Image
im = Image.open('_probe/page_trayreal.png').convert('RGB')
c = im.crop((200,290,440,600)); c = c.resize((c.width*2, c.height*2), Image.NEAREST); c.save('_probe/tray_real_light.png')
print('ok', c.size, im.getpixel((300,430)))
