using System;
using System.Collections.Generic;

namespace QiDianSetup
{
    /// <summary>安装器自己的七语词条表（安装器独立编译，不链接主程序 I18n）。</summary>
    static class SI18n
    {
        public static readonly string[] Codes = { "zh-CN", "en-US", "ja-JP", "ko-KR", "ru-RU", "zh-TW", "de-DE" };
        public static readonly string[] Names = { "简体中文", "English", "日本語", "한국어", "Русский", "繁體中文", "Deutsch" };
        static readonly Dictionary<string, string[]> _tbl = new Dictionary<string, string[]>();
        public static string Lang = "zh-CN";

        static SI18n()
        {
            A("已安装更新版本 ", "Installed version is newer: ", "インストール済みのバージョンが新しい: ", "설치된 버전이 더 최신: ", "Установлена более новая версия: ", "已安裝更新版本 ", "Installierte Version ist neuer: ");
            A("，不执行降级安装", ", downgrade refused", "、ダウングレードは行いません", ", 다운그레이드하지 않습니다", ", откат не выполняется", "，不執行降級安裝", ", Downgrade abgebrochen");
            A("请填写安装位置。", "Please choose an install location.", "インストール先を入力してください。", "설치 위치를 입력하세요.", "Укажите папку установки.", "請填寫安裝位置。", "Installationsordner angeben.");
            A("安装位置必须是完整路径（例如 C:\\Users\\…\\QiDian）。", "The location must be a full path (e.g. C:\\Users\\…\\QiDian).", "完全なパスで指定してください（例 C:\\Users\\…\\QiDian）。", "전체 경로여야 합니다(예 C:\\Users\\…\\QiDian).", "Нужен полный путь (например C:\\Users\\…\\QiDian).", "安裝位置必須是完整路徑（例如 C:\\Users\\…\\QiDian）。", "Der Pfad muss vollständig sein (z. B. C:\\Users\\…\\QiDian).");
            A("路径里含有非法字符。", "The path contains invalid characters.", "パスに使用できない文字があります。", "경로에 잘못된 문자가 있습니다.", "Путь содержит недопустимые символы.", "路徑里含有非法字符。", "Der Pfad enthält ungültige Zeichen.");
            A("路径格式不正确。", "The path format is invalid.", "パスの形式が正しくありません。", "경로 형식이 올바르지 않습니다.", "Неверный формат пути.", "路徑格式不正確。", "Ungültiges Pfadformat.");
            A("不能把安装位置设为磁盘根目录。", "The install location cannot be a drive root.", "ドライブのルートは指定できません。", "드라이브 루트는 지정할 수 없습니다.", "Нельзя установить в корень диска.", "不能把安裝位置設為磁碟根目錄。", "Das Laufwerksroot ist kein gültiger Zielordner.");
            A("该目录是系统目录，不能作为安装位置。", "This is a system folder and cannot be used.", "システムフォルダーは指定できません。", "시스템 폴더는 사용할 수 없습니다.", "Это системная папка, установка невозможна.", "該目錄是系統目錄，不能作為安裝位置。", "Dies ist ein Systemordner und nicht zulässig.");
            A("没有写入该目录的权限，请换一个位置（例如当前用户的应用数据目录）。", "No write permission for this folder; pick another one (e.g. the user AppData folder).", "このフォルダーに書き込めません。別の場所（ユーザーの AppData など）を選んでください。", "이 폴더에 쓸 수 없습니다. 다른 위치(사용자 AppData 등)를 선택하세요.", "Нет прав на запись; выберите другую папку (например AppData пользователя).", "沒有寫入該目錄的權限，請換一個位置（例如目前用戶的應用資料目錄）。", "Kein Schreibrecht für diesen Ordner; anderen Ort wählen (z. B. AppData des Benutzers).");
            A("磁盘可用空间不足，请清理后再安装。", "Not enough free disk space; free up space first.", "ディスクの空き容量が不足しています。", "디스크 여유 공간이 부족합니다.", "Недостаточно свободного места на диске.", "磁碟可用空間不足，請清理后再安裝。", "Zu wenig freier Speicherplatz.");
            A("检查安装位置…", "Checking install location…", "インストール先を確認…", "설치 위치 확인…", "Проверка папки установки…", "檢查安裝位置…", "Installationsort prüfen…");
            A("读取已有安装…", "Reading existing install…", "既存のインストールを読み込み…", "기존 설치 정보 읽기…", "Чтение существующей установки…", "讀取已有安裝…", "Vorhandene Installation lesen…");
            A("，不能降级安装。", ", downgrade is not allowed.", "、ダウングレードできません。", ", 다운그레이드할 수 없습니다.", ", откат версии запрещён.", "，不能降級安裝。", ", Downgrade nicht möglich.");
            A("准备程序文件…", "Preparing files…", "ファイルを準備…", "파일 준비…", "Подготовка файлов…", "準備程式檔案…", "Dateien vorbereiten…");
            A("安装包缺少主程序载荷", "The installer is missing the main program payload", "インストーラーに本体がありません", "설치 관리자에 본체가 없습니다", "В установщике отсутствует основной файл", "安裝包缺少主程式載荷", "Dem Installer fehlt die Programmdatei");
            A("释放主程序…", "Extracting main program…", "本体を展開…", "본체 압축 해제…", "Распаковка программы…", "釋放主程式…", "Hauptprogramm entpacken…");
            A("生成卸载程序…", "Creating uninstaller…", "アンインストーラーを作成…", "제거 프로그램 생성…", "Создание деинсталлятора…", "生成解除安裝程式…", "Deinstallationsprogramm erstellen…");
            A("创建快捷方式…", "Creating shortcuts…", "ショートカットを作成…", "바로 가기 생성…", "Создание ярлыков…", "創建捷徑…", "Verknüpfungen erstellen…");
            A("写入卸载信息…", "Writing uninstall info…", "アンインストール情報を書き込み…", "제거 정보 기록…", "Запись сведений об удалении…", "寫入解除安裝資訊…", "Deinstallationsdaten schreiben…");
            A("设置开机自动托管…", "Enabling autostart…", "自動起動を設定…", "자동 시작 설정…", "Настройка автозапуска…", "設定開機自動托管…", "Autostart einrichten…");
            A("清理开机启动项…", "Removing autostart entry…", "自動起動を削除…", "자동 시작 항목 정리…", "Удаление автозапуска…", "清理開機啟動項…", "Autostarteintrag entfernen…");
            A("登记提权代理…", "Registering elevation agent…", "昇格エージェントを登録…", "권한 상승 에이전트 등록…", "Регистрация агента прав…", "登記提權代理…", "Rechte-Agent registrieren…");
            A("安装完成", "Installation complete", "インストール完了", "설치 완료", "Установка завершена", "安裝完成", "Installation abgeschlossen");
            A("卸载程序", "Uninstaller", "アンインストーラー", "제거 프로그램", "Деинсталлятор", "解除安裝程式", "Deinstallation");
            A("安装程序", "Installer", "インストーラー", "설치 프로그램", "Установщик", "安裝程式", "Installation");
            A("概览", "Overview", "概要", "개요", "Обзор", "概覽", "Übersicht");
            A("位置与选项", "Location & options", "場所とオプション", "위치 및 옵션", "Папка и параметры", "位置與選項", "Ort & Optionen");
            A("完成", "Done", "完了", "완료", "Готово", "完成", "Fertig");
            A(" 卸载", " Uninstall", " アンインストール", " 제거", " Удаление", " 解除安裝", " Deinstallation");
            A(" 安装", " Install", " インストール", " 설치", " Установка", " 安裝", " Installation");
            A("已安装", "Installed", "インストール済み", "설치됨", "Установлено", "已安裝", "Installiert");
            A("安装 ", "Install ", "インストール ", "설치 ", "Установить ", "安裝 ", "Installieren ");
            A("四种起点统一管理：注册表 · 启动文件夹 · 任务计划 · 起点托管", "Four startup sources in one place: Registry · Startup folder · Scheduled tasks · Hosted", "4 種類の起動位置をまとめて管理：レジストリ · スタートアップ · タスク · 管理対象", "네 가지 시작 위치 통합 관리: 레지스트리 · 시작 폴더 · 작업 예약 · 호스팅", "Четыре источника автозапуска: реестр · папка автозагрузки · задачи · управление", "四種起點統一管理：登錄表 · 啟動檔案夾 · 工作排程 · 起點托管", "Vier Startorte gemeinsam verwalten: Registrierung · Autostart-Ordner · Aufgaben · Hosting");
            A("当前安装状态", "Current installation", "現在のインストール状態", "현재 설치 상태", "Текущая установка", "目前安裝狀態", "Aktuelle Installation");
            A("安装状态", "Installation status", "インストール状態", "설치 상태", "Состояние установки", "安裝狀態", "Installationsstatus");
            A("本次安装位置：", "Install location: ", "今回のインストール先: ", "이번 설치 위치: ", "Папка установки: ", "本次安裝位置：", "Installationsort: ");
            A("选择操作", "Choose an action", "操作を選択", "작업 선택", "Выберите действие", "選擇操作", "Aktion wählen");
            A("升级到 v", "Upgrade to v", "v へアップグレード", "v 로 업그레이드", "Обновить до v", "升級到 v", "Upgrade auf v");
            A("修复当前安装", "Repair current install", "現在のインストールを修復", "현재 설치 복구", "Восстановить установку", "修復目前安裝", "Installation reparieren");
            A("卸载已安装版本", "Uninstall installed version", "インストール済みをアンインストール", "설치된 버전 제거", "Удалить установленную версию", "解除安裝已安裝版本", "Installierte Version entfernen");
            A("保留配置与数据，替换为新版本", "Keep settings and data, replace with the new version", "設定とデータを保持して新版に置き換え", "설정과 데이터를 유지하고 새 버전으로 교체", "Сохранить настройки и данные, заменить на новую версию", "保留配置與資料，替換為新版本", "Einstellungen und Daten behalten, neue Version einsetzen");
            A("用本次安装包重新写入当前版本", "Rewrite the current version from this package", "このパッケージで現在のバージョンを書き直す", "이 설치 관리자로 현재 버전 다시 쓰기", "Перезаписать текущую версию из этого пакета", "用本次安裝包重新寫入目前版本", "Aktuelle Version aus diesem Paket neu schreiben");
            A("移除程序、快捷方式与开机启动项", "Remove the program, shortcuts and autostart entry", "プログラム・ショートカット・自動起動を削除", "프로그램, 바로 가기, 자동 시작 항목 제거", "Удалить программу, ярлыки и автозапуск", "移除程式、捷徑與開機啟動項", "Programm, Verknüpfungen und Autostart entfernen");
            A("安装位置", "Install location", "インストール先", "설치 위치", "Папка установки", "安裝位置", "Installationsort");
            A("浏览…", "Browse…", "参照…", "찾기…", "Обзор…", "瀏覽…", "Wählen…");
            A("创建桌面快捷方式", "Create desktop shortcut", "デスクトップにショートカットを作成", "바탕 화면 바로 가기 만들기", "Создать ярлык на рабочем столе", "創建桌面捷徑", "Desktopverknüpfung erstellen");
            A("创建开始菜单快捷方式（含卸载入口）", "Create Start menu shortcuts (incl. uninstall)", "スタート メニューにショートカットを作成（アンインストール含む）", "시작 메뉴 바로 가기 만들기(제거 항목 포함)", "Ярлыки в меню «Пуск» (вкл. удаление)", "創建開始功能表捷徑（含解除安裝入口）", "Startmenü-Verknüpfungen (inkl. Deinstallation)");
            A("开机自动启动托管守护（推荐）", "Start the hosted guard at boot (recommended)", "起動時に管理ガードを自動開始（推奨）", "부팅 시 호스팅 가드 자동 시작(권장)", "Автозапуск агента при входе (рекомендуется)", "開機自動啟動托管守護（推薦）", "Hosting-Wächter beim Start ausführen (empfohlen)");
            A("安装到当前用户目录，无需管理员权限；升级与修复会保留 QiDianData 里的配置、快照与隔离区。\n程序基于 .NET Framework 4.x，Windows 7 SP1 及以上系统自带，无需额外运行库。", "Installs to the current user folder, no admin rights needed; upgrade and repair keep settings, snapshots and quarantine in QiDianData.\nRequires .NET Framework 4.x, included in Windows 7 SP1 and later.", "現在のユーザーフォルダーにインストール（管理者権限不要）。アップグレードと修復では QiDianData の設定・スナップショット・隔離を保持します。\n.NET Framework 4.x が必要です（Windows 7 SP1 以降に標準搭載）。", "현재 사용자 폴더에 설치(관리자 권한 불필요). 업그레이드/복구 시 QiDianData의 설정·스냅샷·격리 영역을 유지합니다.\n.NET Framework 4.x 필요(Windows 7 SP1 이상 기본 포함).", "Устанавливается в папку пользователя без прав администратора; обновление и восстановление сохраняют настройки, снимки и карантин в QiDianData.\nТребуется .NET Framework 4.x (входит в Windows 7 SP1 и новее).", "安裝到目前用戶目錄，無需管理員權限；升級與修復會保留 QiDianData 里的配置、快照與隔離區。\n程式基于 .NET Framework 4.x，Windows 7 SP1 及以上系統自帶，無需額外執行庫。", "Installation im Benutzerordner ohne Adminrechte; Upgrade und Reparatur behalten Einstellungen, Snapshots und Quarantäne in QiDianData.\nBenötigt .NET Framework 4.x (ab Windows 7 SP1 enthalten).");
            A("正在安装", "Installing", "インストール中", "설치 중", "Установка", "正在安裝", "Wird installiert");
            A("程序文件、快捷方式与卸载入口已就位。点击「立即运行」马上开始，或「完成」关闭安装器。", "Program files, shortcuts and the uninstall entry are ready. Click Run now to start, or Done to close the installer.", "プログラム、ショートカット、アンインストール入口が準備できました。「今すぐ実行」で開始、「完了」で閉じます。", "프로그램 파일, 바로 가기, 제거 항목이 준비되었습니다. 「지금 실행」으로 시작하거나 「완료」로 닫으세요.", "Файлы, ярлыки и запись удаления готовы. «Запустить» — начать, «Готово» — закрыть.", "程式檔案、捷徑與解除安裝入口已就位。點擊「立即執行」馬上開始，或「完成」關閉安裝器。", "Programmdateien, Verknüpfungen und Deinstallation sind bereit. «Jetzt starten» öffnet das Programm, «Fertig» schließt den Installer.");
            A("卸载 ", "Uninstall ", "アンインストール ", "제거 ", "Удалить ", "解除安裝 ", "Deinstallieren ");
            A("同时删除配置、备份与隔离区数据", "Also delete settings, backups and quarantine data", "設定・バックアップ・隔離データも削除", "설정·백업·격리 데이터도 삭제", "Также удалить настройки, резервные копии и карантин", "同時刪除配置、備份與隔離區資料", "Einstellungen, Backups und Quarantäne ebenfalls löschen");
            A("程序文件、快捷方式与开机启动项会被移除。勾选上一项会连同 QiDianData 一并删除，之后无法再从启点还原被禁用的启动项。", "Program files, shortcuts and the autostart entry are removed. Checking the box above also deletes QiDianData, after which disabled startup items can no longer be restored from QiDian.", "プログラム・ショートカット・自動起動を削除します。上の項目を選ぶと QiDianData も削除され、無効化した起動項目を启点から復元できなくなります。", "프로그램 파일, 바로 가기, 자동 시작 항목이 제거됩니다. 위 항목을 선택하면 QiDianData도 삭제되어 비활성화한 시작 항목을 치디안에서 복원할 수 없습니다.", "Удаляются файлы, ярлыки и автозапуск. При отметке выше удаляется и QiDianData — восстановить отключённые элементы через QiDian будет невозможно.", "程式檔案、捷徑與開機啟動項會被移除。勾選上一項會連同 QiDianData 一并刪除，之后無法再從啟點還原被禁用的啟動項。", "Programmdateien, Verknüpfungen und Autostart werden entfernt. Mit der Option oben wird auch QiDianData gelöscht – deaktivierte Starteinträge lassen sich dann nicht mehr wiederherstellen.");
            A("上一步", "Back", "戻る", "이전", "Назад", "上一步", "Zurück");
            A("下一步", "Next", "次へ", "다음", "Далее", "下一步", "Weiter");
            A("取消", "Cancel", "キャンセル", "취소", "Отмена", "取消", "Abbrechen");
            A("已安装 v", "Installed v", "インストール済み v", "설치됨 v", "Установлено v", "已安裝 v", "Installiert v");
            A("（比本安装包更新）", "(newer than this package)", "（このパッケージより新しい）", "(이 설치 관리자보다 최신)", "(новее этого пакета)", "（比本安裝包更新）", "(neuer als dieses Paket)");
            A("（与本安装包相同）", "(same as this package)", "（このパッケージと同じ）", "(이 설치 관리자와 동일)", "(такая же версия)", "（與本安裝包相同）", "(gleiche Version)");
            A("重新安装 v", "Reinstall v", "v を再インストール", "v 재설치", "Переустановить v", "重新安裝 v", "v neu installieren");
            A("当前版本更新，通常不需要这一步", "The installed version is newer; this is usually unnecessary", "現在のバージョンの方が新しいため通常は不要", "설치된 버전이 더 최신이라 보통 불필요", "Установленная версия новее, обычно это не нужно", "目前版本更新，通常不需要這一步", "Installierte Version ist neuer, meist nicht nötig");
            A("已自动读取现有安装目录；升级与修复不需要也不允许更改位置。", "The existing install folder was detected automatically; upgrade and repair cannot change it.", "既存のインストール先を自動取得しました。アップグレードと修復では変更できません。", "기존 설치 폴더를 자동으로 읽었습니다. 업그레이드/복구 시 변경할 수 없습니다.", "Папка установки определена автоматически; при обновлении и восстановлении она не меняется.", "已自動讀取現有安裝目錄；升級與修復不需要也不允許更改位置。", "Vorhandener Installationsordner automatisch erkannt; bei Upgrade und Reparatur nicht änderbar.");
            A("已安装更高版本，不能降级；可选择卸载后重新安装。", "A newer version is installed; downgrade is blocked. Uninstall first, then reinstall.", "より新しいバージョンが入っています。ダウングレードできません。アンインストール後に再インストールしてください。", "더 최신 버전이 설치되어 다운그레이드할 수 없습니다. 제거 후 다시 설치하세요.", "Установлена более новая версия, откат запрещён. Удалите и установите заново.", "已安裝更高版本，不能降級；可選擇解除安裝后重新安裝。", "Eine neuere Version ist installiert; kein Downgrade möglich. Erst deinstallieren, dann neu installieren.");
            A("未检测到已安装版本 · 本次为全新安装", "No installed version found · fresh install", "インストール済みバージョンなし · 新規インストール", "설치된 버전 없음 · 새로 설치", "Установленная версия не найдена · чистая установка", "未偵測到已安裝版本 · 本次為全新安裝", "Keine Installation gefunden · Neuinstallation");
            A("默认位置：", "Default location: ", "既定の場所: ", "기본 위치: ", "Папка по умолчанию: ", "預設位置：", "Standardordner: ");
            A("全新安装 v", "Fresh install v", "新規インストール v", "새로 설치 v", "Чистая установка v", "全新安裝 v", "Neuinstallation v");
            A("把程序安装到下方选择的目录", "Install the program into the folder below", "下で選んだフォルダーにインストール", "아래에서 선택한 폴더에 설치", "Установить в выбранную ниже папку", "把程式安裝到下方選擇的目錄", "In den unten gewählten Ordner installieren");
            A("安装到当前用户目录，无需管理员权限。", "Installs to the current user folder; no admin rights needed.", "現在のユーザーフォルダーにインストール（管理者権限不要）。", "현재 사용자 폴더에 설치(관리자 권한 불필요).", "Установка в папку пользователя без прав администратора.", "安裝到目前用戶目錄，無需管理員權限。", "Installation im Benutzerordner ohne Adminrechte.");
            A("当前版本：v", "Current version: v", "現在のバージョン: v", "현재 버전: v", "Текущая версия: v", "目前版本：v", "Aktuelle Version: v");
            A("\r\n安装位置：", "\r\nInstall location: ", "\r\nインストール先: ", "\r\n설치 위치: ", "\r\nПапка установки: ", "\r\n安裝位置：", "\r\nInstallationsort: ");
            A("未检测到已安装版本，无需卸载。", "No installed version found; nothing to uninstall.", "インストール済みバージョンがないため uninstall は不要です。", "설치된 버전이 없어 제거할 필요가 없습니다.", "Установленная версия не найдена, удалять нечего.", "未偵測到已安裝版本，無需解除安裝。", "Keine Installation gefunden, nichts zu deinstallieren.");
            A("开始卸载", "Uninstall now", "アンインストール開始", "제거 시작", "Удалить", "開始解除安裝", "Jetzt deinstallieren");
            A("卸载…", "Uninstall…", "アンインストール…", "제거…", "Удаление…", "解除安裝…", "Deinstallieren…");
            A("开始修复", "Repair now", "修復開始", "복구 시작", "Восстановить", "開始修復", "Jetzt reparieren");
            A("开始升级", "Upgrade now", "アップグレード開始", "업그레이드 시작", "Обновить", "開始升級", "Jetzt aktualisieren");
            A("开始安装", "Install now", "インストール開始", "설치 시작", "Установить", "開始安裝", "Jetzt installieren");
            A("已自动读取现有安装目录，升级 / 修复时不可更改。", "Existing folder detected automatically; cannot be changed during upgrade / repair.", "既存のインストール先を自動取得。アップグレード / 修復時は変更不可。", "기존 설치 폴더 자동 읽기. 업그레이드 / 복구 시 변경 불가.", "Папка определена автоматически; при обновлении / восстановлении недоступна.", "已自動讀取現有安裝目錄，升級 / 修復時不可更改。", "Vorhandener Ordner automatisch erkannt; bei Upgrade / Reparatur nicht änderbar.");
            A("可自定义安装目录，需有写入权限与足够磁盘空间。", "Choose any folder with write permission and enough free space.", "書き込み権限と空き容量のあるフォルダーを指定できます。", "쓰기 권한과 여유 공간이 있는 폴더를 선택하세요.", "Можно выбрать любую папку с правом записи и свободным местом.", "可自定義安裝目錄，需有寫入權限與足夠磁碟空間。", "Ordner mit Schreibrecht und genug freiem Speicher wählbar.");
            A("沿用当前安装位置：", "Using current install location: ", "現在のインストール先を使用: ", "현재 설치 위치 사용: ", "Используется папка: ", "沿用目前安裝位置：", "Aktueller Installationsort: ");
            A("所需空间约 ", "Space needed: about ", "必要な空き容量: 約 ", "필요 공간: 약 ", "Требуется около ", "所需空間約 ", "Benötigt etwa ");
            A("请稍候…", "Please wait…", "お待ちください…", "잠시만 기다리세요…", "Подождите…", "請稍候…", "Bitte warten…");
            A("安装中…", "Installing…", "インストール中…", "설치 중…", "Установка…", "安裝中…", "Wird installiert…");
            A("立即运行", "Run now", "今すぐ実行", "지금 실행", "Запустить", "立即執行", "Jetzt starten");
            A("选择安装位置", "Choose install location", "インストール先を選択", "설치 위치 선택", "Выберите папку установки", "選擇安裝位置", "Installationsort wählen");
            A("目录已更改，点击「下一步」校验。", "Folder changed; click Next to validate.", "フォルダーを変更しました。「次へ」で検証します。", "폴더가 변경되었습니다. 「다음」으로 확인하세요.", "Папка изменена; нажмите «Далее» для проверки.", "目錄已更改，點擊「下一步」校驗。", "Ordner geändert; «Weiter» prüft ihn.");
            A("重试", "Retry", "再試行", "다시 시도", "Повторить", "重試", "Erneut versuchen");
            A("已安装更高版本 v", "A newer version v", "より新しいバージョン v", "더 최신 버전 v", "Более новая версия v", "已安裝更高版本 v", "Neuere Version v");
            A("，不能降级安装。可选择卸载后重新安装。", " is installed; downgrade is blocked. Uninstall first, then reinstall.", " が入っているためダウングレードできません。アンインストール後に再インストールしてください。", " 가 설치되어 다운그레이드할 수 없습니다. 제거 후 다시 설치하세요.", " установлена; откат запрещён. Удалите и установите заново.", "，不能降級安裝。可選擇解除安裝后重新安裝。", " ist installiert; kein Downgrade. Erst deinstallieren, dann neu installieren.");
            A("安装失败：", "Install failed: ", "インストール失敗: ", "설치 실패: ", "Ошибка установки: ", "安裝失敗：", "Installation fehlgeschlagen: ");
            A("已卸载。", "Uninstalled.", "アンインストールしました。", "제거했습니다.", "Удалено.", "已解除安裝。", "Deinstalliert.");
            A("卸载失败：", "Uninstall failed: ", "アンインストール失敗: ", "제거 실패: ", "Ошибка удаления: ", "解除安裝失敗：", "Deinstallation fehlgeschlagen: ");
            A("正在创建快捷方式…", "Creating shortcuts…", "ショートカットを作成中…", "바로 가기 생성 중…", "Создание ярлыков…", "正在創建捷徑…", "Verknüpfungen erstellen…");
            A(" 已就位", " ready", " 準備完了", " 준비 완료", " готово", " 已就位", " bereit");
            A("安装器语言", "Installer language", "インストーラーの言語", "설치 관리자 언어", "Язык установщика", "安裝器語言", "Installersprache");
            A("软件默认语言", "App default language", "アプリの既定の言語", "앱 기본 언어", "Язык программы по умолчанию", "軟體預設語言", "Standardsprache der App");
            A("跟随系统", "Follow system", "システムに従う", "시스템 따르기", "Как в системе", "跟隨系統", "Wie System");
            A("主题偏好", "Theme preference", "テーマ設定", "테마 기본값", "Тема", "主題偏好", "Design");
            A("跟随系统主题", "Follow system theme", "システムのテーマに従う", "시스템 테마 따르기", "Как в системе", "跟隨系統主題", "Systemdesign folgen");
            A("深色", "Dark", "ダーク", "어둡게", "Тёмная", "深色", "Dunkel");
            A("浅色", "Light", "ライト", "밝게", "Светлая", "淺色", "Hell");
            A("无法降级安装", "Downgrade blocked", "ダウングレードできません", "다운그레이드할 수 없음", "Откат версии запрещён", "無法降級安裝", "Downgrade nicht möglich");
            A("已安装更高版本，请先卸载", "A newer version is installed; uninstall it first", "より新しいバージョンが入っています。先にアンインストールしてください", "더 최신 버전이 설치되어 있습니다. 먼저 제거하세요", "Установлена более новая версия; сначала удалите её", "已安裝更高版本，請先解除安裝", "Eine neuere Version ist installiert; zuerst deinstallieren");
            A("覆盖写入同版本，保留配置与数据", "Overwrite the same version, keeping settings and data", "同じバージョンを上書きし、設定とデータを保持", "같은 버전을 덮어쓰고 설정과 데이터 유지", "Перезаписать ту же версию, сохранив настройки и данные", "覆寫寫入同版本，保留設定與資料", "Gleiche Version überschreiben, Einstellungen und Daten behalten");
            A("已安装相同版本；第一项将覆盖写入同版本，配置与数据保留。", "The same version is already installed; the first option overwrites it in place, keeping settings and data.", "同じバージョンがインストール済みです。第一項で上書きし、設定とデータを保持します。", "같은 버전이 설치되어 있습니다. 첫 번째 항목이 덮어쓰며 설정과 데이터를 유지합니다.", "Установлена та же версия; первый пункт перезапишет её, сохранив настройки и данные.", "已安裝相同版本；第一項將覆寫寫入同版本，設定與資料保留。", "Dieselbe Version ist bereits installiert; die erste Option überschreibt sie und behält Einstellungen und Daten.");
            A("开始重装", "Reinstall now", "再インストール開始", "재설치 시작", "Переустановить", "開始重裝", "Jetzt neu installieren");
            A("自定义选项", "Custom options", "カスタム オプション", "사용자 지정 옵션", "Дополнительные параметры", "自定義選項", "Eigene Optionen");
            A("升级与修复会保留 QiDianData 里的配置、快照与隔离区；程序基于 .NET Framework 4.x，Windows 7 SP1 及以上自带。", "Upgrade and repair keep settings, snapshots and quarantine in QiDianData; requires .NET Framework 4.x, included in Windows 7 SP1 and later.", "アップグレードと修復では QiDianData の設定・スナップショット・隔離を保持。.NET Framework 4.x が必要（Windows 7 SP1 以降に標準搭載）。", "업그레이드/복구 시 QiDianData의 설정·스냅샷·격리 유지. .NET Framework 4.x 필요(Windows 7 SP1 이상 포함).", "Обновление и восстановление сохраняют QiDianData; нужен .NET Framework 4.x (есть в Windows 7 SP1 и новее).", "升級與修復會保留 QiDianData 里的配置、快照與隔離區；程式基于 .NET Framework 4.x，Windows 7 SP1 及以上自帶。", "Upgrade und Reparatur behalten QiDianData; .NET Framework 4.x ist ab Windows 7 SP1 enthalten.");
            A("写入默认偏好…", "Writing default preferences…", "既定の設定を書き込み…", "기본 설정 기록…", "Запись настроек по умолчанию…", "寫入預設偏好…", "Standardeinstellungen schreiben…");
            A(" 已安装", " is installed", " はインストール済み", " 설치됨", " установлено", " 已安裝", " ist installiert");
            A(" 卸载程序", " Uninstaller", " アンインストーラー", " 제거 프로그램", " Деинсталлятор", " 解除安裝程式", " Deinstallation");
        }

        static void A(string zh, string en, string ja, string ko, string ru, string tw, string de)
        { _tbl[zh] = new[] { en, ja, ko, ru, tw, de }; }

        public static int Index { get { int i = Array.IndexOf(Codes, Lang); return i < 0 ? 0 : i; } }

        /// <summary>按 Windows 显示语言猜安装器界面语言。</summary>
        public static string Detect()
        {
            string c = "";
            try { c = System.Globalization.CultureInfo.CurrentUICulture.Name; } catch { }
            if (string.IsNullOrEmpty(c)) return "zh-CN";
            c = c.Replace('_', '-');
            int i = Array.IndexOf(Codes, c);
            if (i >= 0) return Codes[i];
            switch (c.Split('-')[0].ToLowerInvariant())
            {
                case "zh":
                    string up = c.ToUpperInvariant();
                    return (up.Contains("TW") || up.Contains("HK") || up.Contains("MO")) ? "zh-TW" : "zh-CN";
                case "ja": return "ja-JP";
                case "ko": return "ko-KR";
                case "ru": return "ru-RU";
                case "de": return "de-DE";
                default: return "en-US";
            }
        }

        public static void Load(string code)
        {
            int i = Array.IndexOf(Codes, code);
            Lang = Codes[i < 0 ? 0 : i];
        }

        public static string S(string zh)
        {
            if (Lang == "zh-CN") return zh;
            string[] v;
            if (!_tbl.TryGetValue(zh, out v)) return zh;
            int i = Array.IndexOf(Codes, Lang) - 1;
            if (i < 0 || i >= v.Length || string.IsNullOrEmpty(v[i])) return zh;
            return v[i];
        }
    }
}
