from PIL import Image
for name,box in [('page_settings',(222,52,300,95)),('page_about',(222,52,300,95)),('page_about',(310,150,760,175))]:
    im = Image.open('H:/Core/自启动管理器/_probe/%s.png' % name).convert('RGB')
    px = list(im.crop(box).getdata())
    from collections import Counter
    c = Counter(px)
    top = [p for p in px if p[0]+p[1]+p[2] > 300]
    print(name, box, 'n_bright', len(top), 'mean_bright', tuple(sum(v)//max(1,len(top)) for v in zip(*top)) if top else None)
    print('   common', c.most_common(4))