for p in ['build/启点启动管理器.exe','dist/启点启动管理器-便携版/启点启动管理器.exe']:
    b = open(p,'rb').read()
    for v in ['1.3.6','1.3.7']:
        pat = v.encode('utf-16-le')
        print(p[-20:], v, b.count(pat))
    print(' ascii 1.3.6/7:', b.count(b'1.3.6'), b.count(b'1.3.7'))
