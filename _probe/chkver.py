import sys
for p in ['build/启点启动管理器.exe','dist/启点启动管理器-便携版/启点启动管理器.exe']:
    b = open(p,'rb').read()
    u16_137 = b'1\x003\x00.\x007\x00'
    u16_136 = b'1\x003\x00.\x006\x00'
    print(p, 'u16 1.3.7:', b.count(u16_137), 'u16 1.3.6:', b.count(u16_136))
