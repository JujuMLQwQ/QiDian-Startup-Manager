D="$LOCALAPPDATA/Temp/qdtest"
OUT="H:/Core/自启动管理器/_probe"
mkdir -p "$OUT"
setlang() {
python -c "
import json,os,sys
p=os.path.join(os.environ['APPDATA'],'QiDian','settings.json')
os.makedirs(os.path.dirname(p),exist_ok=True)
d={}
if os.path.exists(p):
    try: d=json.load(open(p,encoding='utf-8'))
    except Exception: d={}
d['Language']=sys.argv[1]; d['Dark']=True
json.dump(d,open(p,'w',encoding='utf-8'),ensure_ascii=False)
" "$1"
}
setlang en-US
cd "$D" && ./qi.exe --shot="$OUT/ui-en.png"; echo "en exit=$?"
setlang zh-CN
cd "$D" && ./qi.exe --shot="$OUT/ui-zh.png"; echo "zh exit=$?"
ls -l "$OUT/ui-en.png" "$OUT/ui-zh.png"