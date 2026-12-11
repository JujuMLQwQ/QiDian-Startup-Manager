from PIL import Image
im = Image.open('_probe/page_tray.png').crop((230, 305, 410, 575)).resize((360, 540), Image.LANCZOS)
im.save('_probe/tray_zoom.png')
print('ok')
