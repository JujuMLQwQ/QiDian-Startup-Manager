
import io, re
P = r"H:\Core\自启动管理器\src\Core\I18n.cs"
s = io.open(P, encoding="utf-8").read()
lines = s.split("\n")
# extract misplaced block 365..372 (0-based) i.e. file lines 366..373
bad = lines[365:373]
assert bad[0].strip().startswith('A("以管理员身份常驻"'), bad[0]
del lines[365:373]
# find insertion point: the line index of the blank line right before Extra()'s closing brace
# Extra() closing brace is the last standalone '        }' before 'public static int Index'
idx = next(i for i,l in enumerate(lines) if l.startswith("        public static int Index"))
# walk back to the standalone closing brace of Extra()
j = idx - 1
while lines[j].strip() != "}":
    j -= 1
# j is '        }' closing Extra(); insert before the blank line preceding it
ins = j
while ins > 0 and lines[ins-1].strip() == "":
    ins -= 1
lines[ins:ins] = bad
s = "\n".join(lines)
io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("moved", len(bad), "entries; next line:", lines[ins+len(bad)].strip()[:20])
