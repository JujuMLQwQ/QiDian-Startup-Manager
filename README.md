# 启点 · 启动管理器（QiDian Startup Manager）

> **简体中文** · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [Русский](README.ru.md) · [繁體中文](README.zh-TW.md) · [Deutsch](README.de.md)

Windows 自启动项目的统一管理器。系统自带的启动位置很分散——注册表 Run 键、启动文件夹、任务计划的登录/开机触发、开机自动启动的 Windows 服务——本程序把它们全部收进同一个列表，并在其上增加**第五类起点：起点托管**（由启点自己的守护进程按你设定的延迟顺序拉起程序）。

> 版本 1.26.1 · 单文件 exe · 无第三方依赖 · 支持 Windows 7 SP1 / 8 / 8.1 / 10 / 11 · 内置简体中文 / 繁體中文 / English / 日本語 / 한국어 / Русский / Deutsch

[![Release](https://img.shields.io/github/v/release/JujuMLQwQ/QiDian-Startup-Manager?color=7C5CFF&label=release)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/JujuMLQwQ/QiDian-Startup-Manager/total?color=3BA55D&label=downloads)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases)
[![Stars](https://img.shields.io/github/stars/JujuMLQwQ/QiDian-Startup-Manager?color=F5A524&label=stars)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/stargazers)
[![Build](https://img.shields.io/github/actions/workflow/status/JujuMLQwQ/QiDian-Startup-Manager/build.yml?branch=main&label=build)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/actions/workflows/build.yml)
[![License](https://img.shields.io/badge/license-MIT-2F81F7)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%207%20%E2%86%92%2011-0078D4)](docs/%E5%85%BC%E5%AE%B9%E6%80%A7%E8%AF%B4%E6%98%8E.md)

<a href="https://github.com/JujuMLQwQ/QiDian-Startup-Manager">
  <img src="docs/card.svg" alt="启点 · 启动管理器 QiDian Startup Manager" width="830"/>
</a>

![主界面（深色 · 简体中文）](_probe/page_list.png)

![设置页（内嵌页面）](_probe/page_settings.png)

![关于页](_probe/page_about.png)

![操作日志（终端样式）](_probe/page_log.png)

![主界面（English）](_probe/en/page_list.png)

## 五类起点

| 类别 | 覆盖范围 | 说明 |
| --- | --- | --- |
| 注册表 | HKCU / HKLM 的 Run、RunOnce，HKLM Wow6432Node 的 Run/RunOnce，以及 Policies\\Explorer\\Run | 绝大多数安装器的默认做法 |
| 启动文件夹 | 用户启动文件夹、公共启动文件夹 | 解析 .lnk 的目标与参数，.url 读取网址 |
| 任务计划 | 登录触发、开机触发 | 通过 schtasks /query /xml 读取定义 |
| 服务 | HKLM 服务键里的 Windows 服务（默认只列自动启动，可开关显示全部） | 只读全貌（运行状态 / PID / 宿主 / 依赖 / 描述 / 触发器）；逐项切换启动类型与延迟自动启动，可启停当前实例；关键服务已锁定，不删除、不批量操作 |
| 起点托管 | 启点自己的 hosted.json 加 --daemon 守护进程 | 每个程序独立延迟，还可等 CPU 降下来或内存充裕再拉起，避免开机抢资源 |

## 真的在「管理」，不只是添加

- **启用 / 禁用**：行内开关一键切换。禁用不是删除——注册表项被整体序列化进 HKCU\\Software\\QiDian\\Quarantine，启动文件夹里的文件被移到隔离目录并保留元数据，随时可原样还原。
- **编辑**：名称、命令行、工作目录、延迟、是否管理员运行、触发方式（登录/开机）都可改；托管项直接改托管清单。
- **删除**：注册表值、快捷方式文件、计划任务分别按各自语义删除，删除前确认可关。
- **立即运行**、**打开文件位置**、**复制命令行**、**查看详情**（发布者、数字签名状态、文件大小、修改时间、风险评分与理由）。
- **检索与筛选**：全文搜索 + 来源筛选（五类）+ 状态筛选（已禁用 / 有风险 / 文件缺失 / 有重复）+ 统计卡；指向同一程序的条目会打上重复徽章。
- **风险提示**：文件不存在判高风险，位于临时/下载目录判中风险，无签名可执行文件判低风险。
- **托盘常驻**：关闭窗口 / 最小化可分别收进托盘，托盘菜单跟随主题（v1.3.4 自绘圆角菜单），可一键启停自启与管理常驻。
- **日志与备份**：qidian.log 记录每次写入/删除，备份与隔离区目录随时可打开；设置页的「启动项快照」可一键保存四类来源的全量清单，还原前自动再备份并二次确认列明删除 / 恢复项（服务不参与）。

## 界面

WPF 自绘无边框窗口，深浅双主题运行时切换（不重启）：自绘标题栏、侧栏来源/状态筛选、六张统计卡、筛选胶囊、行内状态胶囊与图标列。图标从目标 exe 提取，签名经 WinVerifyTrust 校验。设置、编辑、详情等对话框与主界面同一套配色，暗色下不闪白。

## 更新

当前 **v1.26.2**：自动更新下载 / 解压 / 校验完成后不再自动重启，而是停在待用户确认重启态，主按钮与标题栏胶囊显示「重启更新」，说明「重启后即更新到新版本」；用户不点就一直不交付升级脚本、不退出、不改 LastUpdated，点「稍后重启」可清掉半成品回稳态。点击「重启更新」后先过既有 CanUpgrade 版本闸门，再 Apply → LooksValid → 写一次 LastUpdated → 3 秒定时退出，由既有 apply.bat 覆盖并拉起新版本；AutoUpdater / UpdateChecker 一行未改。关闭询问窗补齐圆角自绘勾选框与同圆角键盘焦点描边，颜色走 Theme.*，只让关闭窗走紧凑骨架，其余弹窗与三态行为不变。所有可见版本号统一为 v{Version} · 安裝版 / 攜帶版；新增 10 条中文文案七语真译且德译写在 A() 之前。新增 updconfirm 五场景与护栏负控，三构建 / 自检 / 七语 40 页灰盒 / 既有专项 / 双形态 / 安装器 / 审计 / 红线 / 总对账全绿。零删除、真机安装与正式卸载键未动；共同署名 DeepSeek + WorkBuddy。

上一版 **v1.26.1**：检查间隔由 6/12/24 小时扩为 6/12/24/168/720/4320 小时六档，新增每周 / 每月 / 每半年三档并七语真译（频率词，不是「一周 / 一个月」这类时长词）；4320 小时换算定时器 Interval 时做上界夹取，不再抛 ArgumentOutOfRangeException，状态栏显示友好名而不是「4320 小时」。关闭时弹内置询问窗（彻底退出 / 保留托盘 / 取消），勾选「记住选择」把 CloseAction 固化为 1 或 2，下次关闭不再弹窗并直接执行记住的决策。弹窗 ShowInTaskbar=false、头部不绑 DragMove、Owner 指向主窗、ResizeMode=NoResize、无边框；新增 UI 词条七语真译且德译写在对应 A() 之前。自动更新机制本轮不动；零删除、真机安装未动；共同署名 DeepSeek + WorkBuddy。

更早的 **v1.26.0**：根治「已升级到 v1.25.9，仍显示发现新版本 v1.25.8、可以自动升级到新版本」的旧结论误报，并消除点「立即更新」下载更旧版本覆盖自身的风险：启动时对账上次检查结论，六层防御把显示与下载两道闸门都绑到「GitHub 上确实有更高版本」，旧结论场景实证服务端 0 请求、`updates/` 零写入；FAILED 回执只在结论变化时提示一次。点「立即更新」后按钮立即禁用并依次显示准备中、正在检查、下载进度、即将重启与重试更新等过渡状态（表现层 `_updStage` + `Derive` 10 参重载，八态状态机不变），不再出现点了没反应、过一会才报失败。检测到更新时自动从 GitHub Release 获取名称与更新说明并在设置页「更新说明」卡片展示，按 80/360/6/120 上限做六步降解净化；没有更新时界面保持原样。Release 正文作为第三方内容不参与七语翻译，新增 6 条 UI 词条已真译。安装器只读 `--dump` / `--silent` 防降级 / 原地升级 / 升级后首启 / 卸载五段 68/68；新增 `updgate` 221 断言、`updflow` 七语、`updnotes` 168 断言三段专项；三构建 / 自检 / 七语 40 页灰盒 / 双形态 / 红线全绿。

更早的 **v1.25.9**：修复「自动更新」严重 bug：启动未联网检查、只从配置恢复上次结论时，资产清单丢失导致点「立即更新」必然误报「新版本还没有可用的便携版资产」；现在结论与 Release 资产清单同源持久化（只认本仓库 Release 与回环探针地址），旧配置缺清单时先补查一次再判定，补查后已是最新也绝不下载旧版覆盖自身。圆角按钮、导航项、胶囊与弹窗按钮不再叠加默认方形虚线焦点框，键盘焦点改为同圆角强调色描边，更新按钮不再穿模。补齐「下载失败，连不上服务器」七语真译，FAILED 回执的误导性提示也改为「更新文件替换失败，请重试」。新增 updassets 专项：同一份探针修复前 10/17 FAIL、修复后 27/0，七语离线 189/189，lazy 补查 7/7，隔离目录端到端 33/33（真下载 → 解压 → 替换 → 回执 OK）；三构建 / 自检 / 七语专项 / 40 页灰盒 / 双形态全绿。

更早的 **v1.25.8**：**窗口最小宽度加宽到 1360 DIP**（高度 860 不变，六处数值同源并在小工作区把实际宽高收敛回工作区）、**浅色主题重设十支分层画刷**（卡片 / 描边 / 次要文字不再与白色背景融合，`CardHover/Bg` 由 1.011 升到 1.087、`TextMuted/Card` 由 2.544 升到 4.587）、**列表卡片整行单击即可进详情页**（保留小箭头，修饰键 / 多选态 / 行内按钮 / 状态胶囊不误触发，双击只进一次，悬停改手型）、**输入框只收窄内边距**（内容区可用高由 18 提至 28/26 DIP，七语混合串、中文输入与 200+ 字符粘贴都不再垂直裁切；高度 / 圆角 / 边框不变）、**德语关于页 3 条真译顺序加固**（`_de` 写在对应 `A()` 之前），三构建 / 自检 / 七语 `traymenu` 140/140 与 `updstate` 336/336 / `cardclick` / `fieldvp` 新专项 / 七语 40 页灰盒 / 双形态全绿；`src/app.manifest`、`-r` 引用集与 6 个 `-resource:` 逐字不变。

> 本版把黑盒（真实渲染 / 隔离安装升级修复卸载 / 七语探针）、白盒（纯函数自检）、灰盒（真实窗口几何量测 + 向导多页截图）三层自检都跑了一遍，并用改动前源码快照做了对照，详见 [CHANGELOG.md](CHANGELOG.md)。

> 托盘图标由程序自动提升显示（写自身路径的 `IsPromoted=1` 并重新注册），不需要手动打开 Windows 的「其他系统托盘图标」开关；换解压目录也照样自动处理。

| 版本 | 主要变化 |
| --- | --- |
| v1.26.2 | 自动更新下载后停待重启态、用户点「重启更新」才交付；关闭询问窗圆角自绘与紧凑留白；版本号统一带安装版 / 便携版；新增 updconfirm 五场景，七语真译，全链路回归全绿 |
| v1.26.1 | 检查间隔六档（6/12/24/168/720/4320 小时，新增每周 / 每月 / 每半年）与七语真译、4320h 定时器夹取、状态栏友好名；关闭内置询问窗三态 + 记住选择（CloseAction 1/2）、不占任务栏 / 不可拖动 / Owner / NoResize / 无边框；closeask 与 updint 两段新专项 + 护栏负控；自动更新机制不动，三构建 / 自检 / 七语 40 页灰盒 / 双形态 / 安装器 / 红线全绿 |
| v1.26.0 | 旧结论误报与降级覆盖根治（六层防御，服务端 0 请求 / `updates/` 零写入）；点更新即禁用的过渡态；GitHub Release 更新说明卡片与 80/360/6/120 净化；安装器 68/68；updgate 221 / updflow 七语 / updnotes 168；三构建 / 自检 / 七语 40 页灰盒 / 双形态全绿 |
| v1.25.9 | 修自动更新恢复态资产丢失 + 清单白名单与补查自愈（不降级覆盖）；8 个圆角样式与弹窗按钮焦点框不再穿模；补 2 条七语真译并修 FAILED 回执文案；updassets 七语 189/189、lazy 7/7、隔离交付 33/33；三构建 / 自检 / 专项 / 灰盒 / 双形态全绿 |
| v1.25.8 | 最小宽度 1360 六处同源 + R1 工作区夹取；浅色十支分层画刷；卡片整行单击进详情；输入框 Padding 收窄并过真实复现门槛；C3 德语顺序加固；三构建 / 自检 / 七语专项 / cardclick / fieldvp / 灰盒 / 双形态全绿 |

更早的版本变化见 [CHANGELOG.md](CHANGELOG.md)。

## 两种打包

### 便携版（解压即用）

解压 启点启动管理器-便携版.zip，双击 启点启动管理器.exe 即可。同目录的 QiDian.portable 是便携标记：安装版与便携版都把全部数据（配置、托管清单、备份、隔离区、图标缓存、升级临时文件）写在 exe 同目录的 QiDianData\\ 下，整个文件夹拷走即可带走全部状态。

### 安装版

运行 启点启动管理器-安装版.exe：自带主程序载荷的安装器，可选择安装位置、是否建桌面/开始菜单快捷方式、是否开机自动拉起托管守护。安装到当前用户目录，默认不需要管理员权限；卸载信息写入 HKCU 的 Uninstall\\QiDianStartupManager，可在「应用和功能」里卸载，也可运行安装目录里的 卸载.exe。

命令行：--silent --dir=PATH、--uninstall、--no-shortcuts。

## 构建

无需 Visual Studio、无需 MSBuild、无需联网：用 Roslyn 编译器直接对 .NET Framework 4.x 的引用程序集编译。

```bash
bash build.sh build/启点启动管理器.exe          # 主程序
bash build_installer.sh                        # 主程序 + 安装版（自动内嵌载荷）
```

自检：`启点启动管理器.exe --selftest`，会真实创建/禁用/启用/删除四类测试项并写 selftest.log。

## 兼容性

| 系统 | 状态 | 备注 |
| --- | --- | --- |
| Windows 11 / 10 | 完整支持 | 深浅主题、任务计划读写、highestAvailable 默认最高可用权限，管理员账户下无需手动提权 |
| Windows 8.1 / 8 | 完整支持 | 同上，无系统级差异 |
| Windows 7 SP1 | 支持 | 需已安装 .NET Framework 4.x（Windows Update 常规补丁即带；系统自带的 3.5.1 不够） |

细节见 docs/兼容性说明.md。

## 目录

```
src/Core/     扫描与管理：注册表、启动文件夹、任务计划、起点托管、枚举/图标/签名、JSON、设置
src/UI/       WPF 界面：MainWindow.xaml（运行时 XamlReader 加载）、Shell 控制器、对话框、主题
src/Tools/    自检用例
src/Setup/    安装器（WinForms 自绘，内嵌主程序）
_probe/       开发期探针与渲染截图
```

## 支持一下

如果启点帮你省下了折腾启动项的时间，欢迎扫码赞赏。金额随意，心意最重要；项目会继续免费开源。

<img src="_assets/reward.png" alt="赞赏二维码" width="360"/>

同一张二维码也内置在软件的「关于 → 项目信息」页里。

## 开源协议

MIT License，全文见 [LICENSE](LICENSE)。可以自由使用、修改、分发，也可以用于商业项目，只需保留版权声明与许可证原文。

**设计与实现**：DeepSeek（Little Code Sauce） · WorkBuddy · **测试与验收**：JujuMLQwQ

> v1.13.1 及之前由 DeepSeek 独立完成；v1.14.0 起由 DeepSeek 与 WorkBuddy 共同推进，JujuMLQwQ 负责测试与验收。

项目主页：[GitHub](https://github.com/JujuMLQwQ) · jujuawa@qq.com · [B 站](https://space.bilibili.com/1756877573)

## 星标趋势

[![Star History Chart](https://api.star-history.com/svg?repos=JujuMLQwQ/QiDian-Startup-Manager&type=Date&theme=dark)](https://star-history.com/#JujuMLQwQ/QiDian-Startup-Manager&Date)

图由 [star-history.com](https://star-history.com) 按天绘制；图慢或没加载出来时，点图打开交互版。