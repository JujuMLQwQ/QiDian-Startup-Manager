# 啟點 · 啟動管理器（QiDian Startup Manager）

> [简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md) · [Русский](README.ru.md) · **繁體中文** · [Deutsch](README.de.md)

Windows 自啟動項目的統一管理器。系統內建的啟動位置很分散——登錄檔 Run 機碼、啟動資料夾、工作排程器的登入/開機觸發、開機自動啟動的 Windows 服務——本程式把它們全部收進同一個清單，並在其上增加**第五類起點：起點託管**（由啟點自己的常駐程式依你設定的延遲順序拉起程式）。

> 版本 1.26.1 · 單檔 exe · 無第三方依賴 · 支援 Windows 7 SP1 / 8 / 8.1 / 10 / 11 · 內建簡體中文 / 繁體中文 / English / 日本語 / 한국어 / Русский / Deutsch

[![Release](https://img.shields.io/github/v/release/JujuMLQwQ/QiDian-Startup-Manager?color=7C5CFF&label=release)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/JujuMLQwQ/QiDian-Startup-Manager/total?color=3BA55D&label=downloads)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases)
[![Stars](https://img.shields.io/github/stars/JujuMLQwQ/QiDian-Startup-Manager?color=F5A524&label=stars)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/stargazers)
[![Build](https://img.shields.io/github/actions/workflow/status/JujuMLQwQ/QiDian-Startup-Manager/build.yml?branch=main&label=build)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/actions/workflows/build.yml)
[![License](https://img.shields.io/badge/license-MIT-2F81F7)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%207%20%E2%86%92%2011-0078D4)](docs/%E5%85%BC%E5%AE%B9%E6%80%A7%E8%AF%B4%E6%98%8E.md)

<a href="https://github.com/JujuMLQwQ/QiDian-Startup-Manager">
  <img src="docs/card.svg" alt="启点 · 启动管理器 QiDian Startup Manager" width="830"/>
</a>

![主介面（深色 · 簡體中文）](_probe/page_list.png)

![設定頁（內嵌頁面）](_probe/page_settings.png)

![關於頁](_probe/page_about.png)

![操作記錄（終端機樣式）](_probe/page_log.png)

![主介面（English）](_probe/en/page_list.png)

## 五類起點

| 類別 | 涵蓋範圍 | 說明 |
| --- | --- | --- |
| 登錄檔 | HKCU / HKLM 的 Run、RunOnce，HKLM Wow6432Node 的 Run/RunOnce，以及 Policies\Explorer\Run | 絕大多數安裝程式的預設做法 |
| 啟動資料夾 | 使用者啟動資料夾、公用啟動資料夾 | 解析 .lnk 的目標與參數，.url 讀取網址 |
| 工作排程 | 登入觸發、開機觸發 | 透過 schtasks /query /xml 讀取定義 |
| 服務 | HKLM 服務機碼裡的 Windows 服務（預設只列自動啟動，可開關顯示全部） | 唯讀全貌（執行狀態 / PID / 宿主 / 相依性 / 描述 / 觸發程序）；逐項切換啟動類型與延遲自動啟動，可啟停目前執行個體；關鍵服務已鎖定，不刪除、不批次操作 |
| 起點託管 | 啟點自己的 hosted.json 加 --daemon 常駐程式 | 每個程式獨立延遲，還可等 CPU 降下來或記憶體充裕再拉起，避免開機搶資源 |

## 真的在「管理」，不只是新增

- **啟用 / 停用**：行內開關一鍵切換。停用不是刪除——登錄檔值被整體序列化進 HKCU\Software\QiDian\Quarantine，啟動資料夾裡的檔案被移到隔離目錄並保留中繼資料，隨時可原樣還原。
- **編輯**：名稱、命令列、工作目錄、延遲、是否以管理員執行、觸發方式（登入/開機）都可改；託管項直接改託管清單。
- **刪除**：登錄檔值、捷徑檔、排程工作分別按各自語意刪除，刪除前確認可關。
- **立即執行**、**開啟檔案位置**、**複製命令列**、**檢視詳情**（發行者、數位簽章狀態、檔案大小、修改時間、風險評分與理由）。
- **檢索與篩選**：全文搜尋 + 來源篩選（五類）+ 狀態篩選（已停用 / 有風險 / 檔案缺失 / 有重複）+ 統計卡；指向同一程式的條目會加上重複徽章。
- **風險提示**：檔案不存在判高風險，位於暫存/下載目錄判中風險，無簽章可執行檔判低風險。
- **系統匣常駐**：關閉視窗 / 最小化可分別收進系統匣，系統匣選單跟隨主題（v1.3.4 自繪圓角選單），可一鍵啟停自啟與管理常駐。
- **記錄與備份**：qidian.log 記錄每次寫入/刪除，備份與隔離區目錄隨時可開啟；設定頁的「啟動項快照」可一鍵保存四類來源的全量清單，還原前自動再備份並二次確認列明刪除 / 恢復項（服務不參與）。

## 介面

WPF 自繪無邊框視窗，深淺雙主題執行時切換（不重啟）：自繪標題列、側欄來源/狀態篩選、六張統計卡、篩選膠囊、行內狀態膠囊與圖示欄。圖示從目標 exe 擷取，簽章經 WinVerifyTrust 驗證。設定、編輯、詳情等對話框與主介面同一套配色，暗色下不閃白。

## 更新

目前 **v1.26.2**：自動更新下載 / 解壓 / 校驗完成後不再自動重啟，而是停在使用者確認重啟態；主按鈕與標題欄膠囊顯示「重啟更新」，說明「重啟後即更新到新版本」。使用者不點就一直不交付升級腳本、不退出、不改 LastUpdated；點「稍後重啟」可清掉半成品回穩態。點「重啟更新」後先過既有 CanUpgrade 版本閘門，再 Apply → LooksValid → 寫一次 LastUpdated → 3 秒定時退出，由既有 apply.bat 覆蓋並拉起新版本；AutoUpdater / UpdateChecker 一行未改。關閉詢問窗補齊圓角自繪勾選框與同圓角鍵盤焦點描邊，顏色走 Theme.*，只讓關閉窗走緊湊骨架，其餘彈窗與三態行為不變。所有可見版本號統一為 v{Version} · 安裝版 / 攜帶版；新增 10 條中文文案七語真譯且德譯寫在 A() 之前。新增 updconfirm 五場景與護欄負控，三構建 / 自檢 / 七語 40 頁灰盒 / 既有專項 / 雙形態 / 安裝器 / 審計 / 紅線 / 總對帳全綠。零刪除、真機安裝與正式卸載鍵未動；共同署名 DeepSeek + WorkBuddy。

上一版 **v1.26.1**：檢查間隔由 6/12/24 小時擴為 6/12/24/168/720/4320 小時六檔，新增每週 / 每月 / 每半年三檔並七語真譯（頻率詞，不是「一週 / 一個月」這類時長詞）；4320 小時換算計時器 Interval 時做上界夾取，不再擲出 ArgumentOutOfRangeException，狀態列顯示易讀名稱而非「4320 小時」。關閉時彈出內建詢問視窗（徹底退出 / 保留系統匣 / 取消），勾選「記住選擇」把 CloseAction 固化為 1 或 2，下次關閉不再彈窗並直接執行記住的決策。視窗 ShowInTaskbar=false、標頭不綁 DragMove、Owner 指向主窗、ResizeMode=NoResize、無邊框；新增 UI 詞條七語真譯，德譯寫在對應 A() 之前。自動更新機制本輪不動；零刪除、真機安裝未動；共同署名 DeepSeek + WorkBuddy。

更早的 **v1.26.0**：根治「已升級到 v1.25.9，仍顯示發現新版本 v1.25.8、可以自動升級到新版本」的舊結論誤報，並消除點「立即更新」下載更舊版本覆蓋自身的風險：啟動時對帳上次檢查結論，六層防禦把顯示與下載兩道閘門都綁到「GitHub 上確實有更高版本」，舊結論場景實證伺服端 0 請求、`updates/` 零寫入；FAILED 回執只在結論變化時提示一次。點「立即更新」後按鈕立即停用並依序顯示準備中、正在檢查、下載進度、即將重啟與重試更新等過渡狀態（表現層 `_updStage` + `Derive` 10 參多載，八態狀態機不變），不再出現點了沒反應、過一會才報失敗。偵測到更新時自動從 GitHub Release 取得名稱與更新說明並在設定頁「更新說明」卡片呈現，按 80/360/6/120 上限做六步降解淨化；沒有更新時介面保持原樣。Release 正文視為第三方內容不參與七語翻譯，新增 6 條 UI 詞條已真譯。安裝器唯讀 `--dump` / `--silent` 防降級 / 原地升級 / 升級後首啟 / 卸載五段 68/68；新增 `updgate` 221 斷言、`updflow` 七語、`updnotes` 168 斷言三段專項；三建置 / 自檢 / 七語 40 頁灰盒 / 雙形態 / 紅線全綠。

更早的 **v1.25.9**：修掉「自動更新」嚴重 bug：啟動未連網檢查、只從設定還原上次結論時，資產清單遺失，點「立即更新」必然誤報「新版本還沒有可用的便攜版資產」；現在結論與 Release 資產清單同源持久化（只認本倉庫 Release 與回環探針位址），舊設定缺清單時先補查一次再判定，補查後已是最新也絕不下載舊版覆蓋自身。圓角按鈕、導覽項、膠囊與彈窗按鈕不再疊預設方形虛線焦點框，鍵盤焦點改為同圓角強調色描邊，更新按鈕不再穿模。補齊「下載失敗，連不上伺服器」七語真譯，FAILED 回執的誤導性提示也改為「更新檔案替換失敗，請重試」。新增 updassets 專項：同一份探針修復前 10/17 FAIL、修復後 27/0，七語離線 189/189，lazy 補查 7/7，隔離目錄端到端 33/33（真下載 → 解壓 → 替換 → 回執 OK）；三建置 / 自檢 / 七語專項 / 40 頁灰盒 / 雙形態全綠。

更早的 **v1.25.8**：**視窗最小寬度加寬到 1360 DIP**（高度 860 不變，六處數值同源並在小工作區把實際寬高收斂回工作區）、**淺色主題重設十支分層筆刷**（卡片 / 描邊 / 次要文字不再與白色背景融合，`CardHover/Bg` 由 1.011 升到 1.087、`TextMuted/Card` 由 2.544 升到 4.587）、**列表卡片整行單擊即可進詳情頁**（保留小箭頭，修飾鍵 / 多選態 / 行內按鈕 / 狀態膠囊不誤觸發，雙擊只進一次，懸停改手型）、**輸入框只收窄內邊距**（內容區可用高由 18 提至 28/26 DIP，七語混合串、中文輸入與 200+ 字元貼上都不再垂直裁切；高度 / 圓角 / 邊框不變）、**德語關於頁 3 條真譯順序加固**（`_de` 寫在對應 `A()` 之前），三建置 / 自檢 / 七語 `traymenu` 140/140 與 `updstate` 336/336 / `cardclick` / `fieldvp` 新專項 / 七語 40 頁灰盒 / 雙形態全綠；`src/app.manifest`、`-r` 參照集與 6 個 `-resource:` 逐字不變。

> 本版把黑盒（真實渲染 / 隔離安裝升級修復卸載 / 七語探針）、白盒（純函式自檢）、灰盒（真實視窗幾何量測 + 精靈多頁截圖）三層自檢都跑了一遍，並用改動前源碼快照做了對照，詳見 [CHANGELOG.md](CHANGELOG.md)。

> 系統匣圖示由程式自動提升顯示（寫自身路徑的 `IsPromoted=1` 並重新註冊），不需要手動開啟 Windows 的「其他系統匣圖示」開關；換解壓目錄也照樣自動處理。

| 版本 | 主要變化 |
| --- | --- |
| v1.26.2 | 自動更新下載後停在待重啟態、使用者點「重啟更新」才交付；關閉詢問窗圓角自繪與緊湊留白；版本號統一帶安裝版 / 便携版；新增 updconfirm 五場景，七語真譯，全回歸全綠 |
| v1.26.1 | 檢查間隔六檔（6/12/24/168/720/4320 小時，新增每週 / 每月 / 每半年）與七語真譯、4320h 計時器夾取、狀態列易讀名稱；關閉內建詢問視窗三態 + 記住選擇（CloseAction 1/2）、不佔工作列 / 不可拖曳 / Owner / NoResize / 無邊框；closeask 與 updint 兩段新專項 + 護欄負控；自動更新機制不動，三建置 / 自檢 / 七語 40 頁灰盒 / 雙形態 / 安裝器 / 紅線全綠 |
| v1.26.0 | 舊結論誤報與降級覆蓋根治（六層防禦，伺服端 0 請求 / `updates/` 零寫入）；點更新即禁用的過渡態；GitHub Release 更新說明卡片與 80/360/6/120 淨化；安裝器 68/68；updgate 221 / updflow 七語 / updnotes 168；三建置 / 自檢 / 七語 40 頁灰盒 / 雙形態全綠 |
| v1.25.9 | 修自動更新還原態資產遺失 + 清單白名單與補查自癒（不降級覆蓋）；8 個圓角樣式與彈窗按鈕焦點框不再穿模；補 2 條七語真譯並修 FAILED 回執文案；updassets 七語 189/189、lazy 7/7、隔離交付 33/33；三建置 / 自檢 / 專項 / 灰盒 / 雙形態全綠 |
| v1.25.8 | 最小寬度 1360 六處同源 + R1 工作區夾取；淺色十支分層筆刷；卡片整行單擊進詳情；輸入框 Padding 收窄並過真實複現門檻；C3 德語順序加固；三建置 / 自檢 / 七語專項 / cardclick / fieldvp / 灰盒 / 雙形態全綠 |

更早的版本變化見 [CHANGELOG.md](CHANGELOG.md)。

## 兩種打包

### 攜帶版（解壓即用）

解壓 启点启动管理器-便携版.zip，雙擊 启点启动管理器.exe 即可。同目錄的 QiDian.portable 是攜帶標記：安裝版與攜帶版都把全部資料（設定、託管清單、備份、隔離區、圖示快取、升級暫存檔）寫在 exe 同目錄的 QiDianData\ 下，整個資料夾拷走即可帶走全部狀態。

### 安裝版

執行 启点启动管理器-安装版.exe：自帶主程式載荷的安裝器，可選擇安裝位置、是否建立桌面/開始功能表捷徑、是否開機自動拉起託管常駐。安裝到目前使用者目錄，預設不需要管理員權限；卸載資訊寫入 HKCU 的 Uninstall\QiDianStartupManager，可在「應用程式和功能」裡卸載，也可執行安裝目錄裡的 卸载.exe。

命令列：--silent --dir=PATH、--uninstall、--no-shortcuts。

## 建置

無需 Visual Studio、無需 MSBuild、無需連網：用 Roslyn 編譯器直接對 .NET Framework 4.x 的參考組件編譯。

```bash
bash build.sh build/启点启动管理器.exe          # 主程序
bash build_installer.sh                        # 主程序 + 安装版（自动内嵌载荷）
```

自檢：`启点启动管理器.exe --selftest`，會真實建立/停用/啟用/刪除四類測試項並寫 selftest.log。

## 相容性

| 系統 | 狀態 | 備註 |
| --- | --- | --- |
| Windows 11 / 10 | 完整支援 | 深淺主題、工作排程讀寫、highestAvailable 預設最高可用權限，管理員帳戶下無需手動提權 |
| Windows 8.1 / 8 | 完整支援 | 同上，無系統級差異 |
| Windows 7 SP1 | 支援 | 需已安裝 .NET Framework 4.x（Windows Update 一般更新即帶；系統內建的 3.5.1 不夠） |

細節見 docs/兼容性说明.md。

## 目錄

```
src/Core/     掃描與管理：登錄檔、啟動資料夾、工作排程、起點託管、列舉/圖示/簽章、JSON、設定
src/UI/       WPF 介面：MainWindow.xaml（執行時 XamlReader 載入）、Shell 控制器、對話框、主題
src/Tools/    自檢用例
src/Setup/    安裝器（WinForms 自繪，內嵌主程式）
_probe/       開發期探針與渲染截圖
```

## 支持一下

如果啟點幫你省下了折騰啟動項的時間，歡迎掃碼贊助。金額隨意，心意最重要；專案會繼續免費開源。

<img src="_assets/reward.png" alt="赞赏二维码" width="360"/>

同一張 QR 碼也內建在軟體的「關於 → 專案資訊」頁裡。

## 開源授權

MIT License，全文見 [LICENSE](LICENSE)。可以自由使用、修改、散佈，也可以用於商業專案，只需保留版權聲明與授權條款原文。

**設計與實作**：DeepSeek（Little Code Sauce） · WorkBuddy · **測試與驗收**：JujuMLQwQ

> v1.13.1 及之前由 DeepSeek 獨立完成；v1.14.0 起由 DeepSeek 與 WorkBuddy 共同推進，JujuMLQwQ 負責測試與驗收。

專案首頁：[GitHub](https://github.com/JujuMLQwQ) · jujuawa@qq.com · [B 站](https://space.bilibili.com/1756877573)

## 星標趨勢

[![Star History Chart](https://api.star-history.com/svg?repos=JujuMLQwQ/QiDian-Startup-Manager&type=Date&theme=dark)](https://star-history.com/#JujuMLQwQ/QiDian-Startup-Manager&Date)

圖由 [star-history.com](https://star-history.com) 按天繪製；圖慢或沒載出來時，點圖開啟互動版。
