# 启点 · 启动管理器（QiDian Startup Manager）

Windows 自启动项目的统一管理器。系统自带的启动位置很分散——注册表 Run 键、启动文件夹、任务计划的登录/开机触发、开机自动启动的 Windows 服务——本程序把它们全部收进同一个列表，并在其上增加**第五类起点：软件托管**（由启点自己的守护进程按你设定的延迟顺序拉起程序）。

> 版本 1.16.3 · 单文件 exe · 无第三方依赖 · 支持 Windows 7 SP1 / 8 / 8.1 / 10 / 11 · 内置简体中文 / English / 日本語 / 한국어 / Русский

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
| 软件托管 | 启点自己的 hosted.json 加 --daemon 守护进程 | 每个程序独立延迟，还可等 CPU 降下来或内存充裕再拉起，避免开机抢资源 |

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

当前 **v1.16.3**：三个真 bug 一次收口——窗口最小尺寸锁在默认打开的 **1300×860**（此前的最大化钩子吞掉了 `WM_GETMINMAXINFO`，导致可以无限拖小）；托盘改用原生 `Shell_NotifyIcon` 自己管理注册、回调与 Explorer 重启后的重建；最小化回归系统标准行为，任务栏图标保留、托盘图标常驻，只有点关闭才隐藏任务栏图标。仍由 **DeepSeek 与 WorkBuddy 共同推进**。

> Windows 11 默认隐藏新应用的托盘图标：在「设置 → 个性化 → 任务栏 → 其他系统托盘图标」里把「启点」打开一次即可常驻；便携版每次换解压目录都算新路径，需要再开一次。

上一版 **v1.16.2**：交互反馈与布局一致性收口。修掉「没有匹配的启动项」因为没指定 Grid 行而贴在页面顶部的布局 bug，现在落在列表可视区中部；六张统计卡统一按下反馈，前五张可点击跳转到对应来源筛选，第六张「系统已运行」切换时分秒 / 天数时数字淡出淡入上浮，不再一瞬间就换；添加启动项与详情页的内容区改为占满宽度；托盘图标加注册兜底与延迟补注册。

| 版本 | 主要变化 |
| --- | --- |
| v1.16.3 | 最小尺寸真 bug 修复（`ptMinTrackSize`）、原生托盘注册与重建、最小化 / 关闭行为回归标准、旧配置一次性迁移、便携版托盘就位提示；1 条功能词条 + 5 条关于页词条、自检 66 + 128 项 |
| v1.16.2 | 空态位置修复、六张统计卡点击反馈与跳转、时长卡切换过渡、编辑器 / 详情页占满宽度、托盘注册兜底与自检诊断；1 条功能词条 + 5 条关于页词条、自检 66 + 128 项通过 |

更早的版本变化见 [CHANGELOG.md](CHANGELOG.md)。

## 两种打包

### 便携版（解压即用）

解压 启点启动管理器-便携版.zip，双击 启点启动管理器.exe 即可。同目录的 QiDian.portable 是便携标记：有它时全部数据（配置、托管清单、备份、隔离区、图标缓存）写在 exe 同目录的 QiDianData\\ 下，整个文件夹拷走即可带走全部状态。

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
| Windows 11 / 10 | 完整支持 | 深浅主题、任务计划读写、提权代理（一次 UAC，常驻代做特权写入） |
| Windows 8.1 / 8 | 完整支持 | 同上，无系统级差异 |
| Windows 7 SP1 | 支持 | 需已安装 .NET Framework 4.x（Windows Update 常规补丁即带；系统自带的 3.5.1 不够） |

细节见 docs/兼容性说明.md。

## 目录

```
src/Core/     扫描与管理：注册表、启动文件夹、任务计划、软件托管、枚举/图标/签名、JSON、设置
src/UI/       WPF 界面：MainWindow.xaml（运行时 XamlReader 加载）、Shell 控制器、对话框、主题
src/Tools/    自检用例
src/Setup/    安装器（WinForms 自绘，内嵌主程序）
_probe/       开发期探针与渲染截图
```

## 开源协议

MIT License，全文见 [LICENSE](LICENSE)。可以自由使用、修改、分发，也可以用于商业项目，只需保留版权声明与许可证原文。

**设计与实现**：DeepSeek（Little Code Sauce） · WorkBuddy · **测试与验收**：JujuMLQwQ

> v1.13.1 及之前由 DeepSeek 独立完成；v1.14.0 起由 DeepSeek 与 WorkBuddy 共同推进，JujuMLQwQ 负责测试与验收。

项目主页：[GitHub](https://github.com/JujuMLQwQ) · jujuawa@qq.com · [B 站](https://space.bilibili.com/1756877573)

## 星标趋势

[![Star History Chart](https://api.star-history.com/svg?repos=JujuMLQwQ/QiDian-Startup-Manager&type=Date&theme=dark)](https://star-history.com/#JujuMLQwQ/QiDian-Startup-Manager&Date)

图由 [star-history.com](https://star-history.com) 按天绘制；图慢或没加载出来时，点图打开交互版。