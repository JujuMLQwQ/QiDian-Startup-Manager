# 启点 · スタートアップマネージャー（QiDian Startup Manager）

> [简体中文](README.md) · [English](README.en.md) · **日本語** · [한국어](README.ko.md) · [Русский](README.ru.md) · [繁體中文](README.zh-TW.md) · [Deutsch](README.de.md)

Windows の自動起動項目を一か所で管理するツールです。Windows の起動位置はレジストリの Run キー、スタートアップ フォルダー、タスク スケジューラのログオン／起動トリガー、起動時に自動開始される Windows サービスと分散しています。启点はそれらをすべて一つの一覧に集約し、さらに**第五の起動元「ホスト起動」**を追加します。これは启点自身のデーモンが、利用者が設定した遅延順に従ってプログラムを起動する仕組みです。

> バージョン 1.25.9 · 単一ファイル exe · サードパーティ依存なし · Windows 7 SP1 / 8 / 8.1 / 10 / 11 対応 · 簡体字中国語 / 繁体字中国語 / English / 日本語 / 한국어 / Русский / Deutsch を内蔵

[![Release](https://img.shields.io/github/v/release/JujuMLQwQ/QiDian-Startup-Manager?color=7C5CFF&label=release)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/JujuMLQwQ/QiDian-Startup-Manager/total?color=3BA55D&label=downloads)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/releases)
[![Stars](https://img.shields.io/github/stars/JujuMLQwQ/QiDian-Startup-Manager?color=F5A524&label=stars)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/stargazers)
[![Build](https://img.shields.io/github/actions/workflow/status/JujuMLQwQ/QiDian-Startup-Manager/build.yml?branch=main&label=build)](https://github.com/JujuMLQwQ/QiDian-Startup-Manager/actions/workflows/build.yml)
[![License](https://img.shields.io/badge/license-MIT-2F81F7)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%207%20%E2%86%92%2011-0078D4)](docs/%E5%85%BC%E5%AE%B9%E6%80%A7%E8%AF%B4%E6%98%8E.md)

<a href="https://github.com/JujuMLQwQ/QiDian-Startup-Manager">
  <img src="docs/card.svg" alt="启点 · 启动管理器 QiDian Startup Manager" width="830"/>
</a>

![メイン画面（ダーク · 簡体字中国語）](_probe/page_list.png)

![設定ページ（埋め込みページ）](_probe/page_settings.png)

![バージョン情報ページ](_probe/page_about.png)

![操作ログ（端末風表示）](_probe/page_log.png)

![メイン画面（English）](_probe/en/page_list.png)

## 5 種類の起動元

| 種類 | 対象範囲 | 説明 |
| --- | --- | --- |
| レジストリ | HKCU / HKLM の Run、RunOnce、HKLM Wow6432Node の Run/RunOnce、Policies\Explorer\Run | 大半のインストーラーが既定で使う方式 |
| スタートアップ フォルダー | ユーザー用・共通用のスタートアップ フォルダー | .lnk のターゲットと引数を解析し、.url は URL を読み取る |
| タスク スケジューラ | ログオントリガー、起動トリガー | schtasks /query /xml で定義を読み取る |
| サービス | HKLM のサービス キーにある Windows サービス（既定は自動起動のみ、全表示に切替可） | 全体像は読み取り専用（実行状態 / PID / ホスト / 依存関係 / 説明 / トリガー）。項目ごとに開始の種類と遅延自動開始を切り替え、実行中のインスタンスを開始・停止可能。重要なサービスはロックされ、削除や一括操作は行わない |
| ホスト起動 | 启点の hosted.json と --daemon デーモン | プログラムごとに独立した遅延を設定でき、CPU が落ち着くまで／メモリに余裕ができるまで待ってから起動することも可能。起動時のリソース競合を避けられる |

## ただ追加するだけでなく、本当に「管理」する

- **有効 / 無効**：行内のスイッチで切り替え。無効化は削除ではありません。レジストリ値は丸ごと HKCU\Software\QiDian\Quarantine にシリアライズされ、スタートアップ フォルダーのファイルはメタデータを保持したまま隔離ディレクトリへ移動します。いつでも元の状態に戻せます。
- **編集**：名前、コマンド ライン、作業ディレクトリ、遅延、管理者として実行するか、トリガー（ログオン／起動）を変更可能。ホスト項目はホスト一覧を直接編集します。
- **削除**：レジストリ値、ショートカット、スケジュールされたタスクをそれぞれの方式に従って削除します。削除前の確認はオフにできます。
- **今すぐ実行**、**ファイルの場所を開く**、**コマンド ラインをコピー**、**詳細を表示**（発行元、デジタル署名の状態、ファイル サイズ、更新日時、リスク評価とその根拠）。
- **検索と絞り込み**：全文検索 ＋ 起動元フィルター（5 種類）＋ 状態フィルター（無効 / リスクあり / ファイル欠落 / 重複）＋ 統計カード。同じプログラムを指す項目には重複バッジが付きます。
- **リスクのヒント**：ファイルが存在しない場合は高リスク、一時／ダウンロード フォルダー内は中リスク、署名のない実行ファイルは低リスク。
- **トレイ常駐**：ウィンドウを閉じる／最小化したとき、それぞれトレイへ収められます。トレイ メニューはテーマに追従し（v1.3.4 以降は自作の角丸メニュー）、自動起動と常駐をワンクリックで切り替えられます。
- **ログとバックアップ**：qidian.log に書き込み・削除のたびに記録し、バックアップと隔離ディレクトリはいつでも開けます。設定ページの「起動項目スナップショット」は 4 種類の起動元の全一覧をワンクリックで保存し、復元時には自動で再度バックアップを取ったうえで、削除／復元する項目を一覧する二次確認を行います（サービスは対象外）。

## インターフェース

WPF で自作した枠なしウィンドウ。ライト／ダークの 2 テーマを再起動なしで切り替えられます。自作タイトル バー、サイドバーの起動元／状態フィルター、6 枚の統計カード、フィルターのカプセル、行内の状態カプセルとアイコン列を備えます。アイコンは対象 exe から抽出し、署名は WinVerifyTrust で検証します。設定・編集・詳細の各ダイアログもメイン画面と同じ配色で、ダーク表示時に白くちらつきません。

## アップデート

現在の **v1.25.9**：自動更新の重大な不具合を修正：起動時にオンライン確認を行わず前回の結果だけを復元した場合、アセット一覧が失われ、「今すぐ更新」を押すと必ず「このリリースにポータブル版がまだありません」と誤表示されていました。現在は確認結果と Release アセット一覧を同源で保存し（本リポジトリの Release URL とループバックのプローブ URL のみ許可）、一覧が無い旧設定では一度だけ再確認してから判定し、再確認で新版が無ければ古いパッケージを上書きしません。角丸ボタン・ナビ項目・チップ・ダイアログのボタンに既定の四角い破線フォーカス枠が重ならなくなり、キーボードフォーカスは同じ角丸枠のアクセント色描線で示します。「ダウンロードに失敗しました。サーバーに接続できません」の七言語真訳を補い、FAILED 回報の誤解を招く文言も修正しました。新規 updassets 専項：同一プローブで修正前 10/17 FAIL、修正後 27/0、七言語 189/189、lazy 再確認 7/7、隔離ディレクトリの端到端 33/33（実ダウンロード→展開→置換→OK 回報）；三ビルド・自己検査・七言語専項・40 ページ灰盒・両形態すべて緑。

前版の **v1.25.8**：**ウィンドウの最小幅を 1360 DIP に拡大**（高さ 860 は据え置き、6 か所の数値を同源にし小さな作業領域では実際の幅・高さを収束）、**ライトテーマのブラシ 10 本を階層ごとに再設定**（カード・枠線・補助テキストが白背景に溶けなくなり、`CardHover/Bg` は 1.011→1.087、`TextMuted/Card` は 2.544→4.587）、**一覧カードの行全体をシングルクリックで詳細へ**（小さな矢印は残し、修飾キー・複数選択・行内ボタン・状態バッジは誤発動せず、ダブルクリックは 1 回だけ、ホバーは手のカーソル）、**入力欄は内側余白のみ縮小**（使える高さが 18→28/26 DIP になり、7 言語混在文字列・中国語入力・200 文字超の貼り付けでも縦に切れません。高さ・角丸・枠線は不変）、**ドイツ語「バージョン情報」3 件の訳を順序面でも補強**（`_de` を対応する `A()` より前に記述）。3 種ビルド・自己検査・七言語 `traymenu` 140/140 と `updstate` 336/336・新規 `cardclick` / `fieldvp` 検査・七言語 40 ページグレーボックス・両形態すべて緑。`src/app.manifest`、`-r` 参照セット、6 個の `-resource:` は一字も変えていません。

> この版では、ブラックボックス（実際の描画／隔離環境でのインストール・更新・修復・アンインストール／7 言語プローブ）、ホワイトボックス（純粋関数のセルフテスト）、グレーボックス（実際のウィンドウ形状の計測 ＋ ウィザード複数ページのスクリーンショット）という三層のセルフチェックを一通り実行し、変更前のソース スナップショットと照合しました。詳しくは [CHANGELOG.md](CHANGELOG.md) を参照してください。

> トレイ アイコンはプログラムが自動的に表示を昇格させます（自身のパスの `IsPromoted=1` を書き込んで再登録）。Windows の「その他のシステム トレイ アイコン」設定を手で開く必要はなく、解凍先のフォルダーを変えても同じように処理されます。

| バージョン | 主な変更 |
| --- | --- |
| v1.25.9 | 自動更新の復元時アセット消失をホワイトリストと再確認で修正（旧版上書きなし）、角丸フォーカス描線、2 件の七言語真訳と FAILED 文言修正、updassets 七言語 189/189・lazy 7/7・隔離配信 33/33、三ビルド / 自己検査 / 専項 / 灰盒 / 両形態すべて緑 |
| v1.25.8 | 最小幅 1360 を 6 か所同源 + 作業領域への収束、ライトテーマ 10 本再設定、カード行クリックで詳細、入力欄は実再現ゲートを経た余白のみ修正、ドイツ語順序補強。ビルド・自己検査・七言語・cardclick / fieldvp・グレーボックス・両形態すべて緑 |

それ以前の変更は [CHANGELOG.md](CHANGELOG.md) を参照してください。

## 2 種類のパッケージ

### ポータブル版（解凍してすぐ使える）

启点启动管理器-便携版.zip を解凍し、启点启动管理器.exe をダブルクリックします。同じディレクトリの QiDian.portable がポータブルの目印です。インストール版・ポータブル版のどちらも、すべてのデータ（設定、ホスト一覧、バックアップ、隔離領域、アイコン キャッシュ、アップグレード一時ファイル）を exe と同じディレクトリの QiDianData\ に書き込みます。フォルダーごとコピーすれば状態をそのまま持ち運べます。

### インストール版

启点启动管理器-安装版.exe を実行します。メイン プログラムのペイロードを内蔵したインストーラーで、インストール先、デスクトップ／スタート メニューのショートカットを作るか、起動時にホスト デーモンを自動で立ち上げるかを選べます。現在のユーザーのディレクトリにインストールするため、通常は管理者権限が不要です。アンインストール情報は HKCU の Uninstall\QiDianStartupManager に書き込まれ、「アプリと機能」から削除できるほか、インストール ディレクトリの 卸载.exe を実行しても削除できます。

コマンド ライン：--silent --dir=PATH、--uninstall、--no-shortcuts。

## ビルド

Visual Studio も MSBuild もネットワークも不要です。Roslyn コンパイラで .NET Framework 4.x の参照アセンブリに対して直接コンパイルします。

```bash
bash build.sh build/启点启动管理器.exe          # 主程序
bash build_installer.sh                        # 主程序 + 安装版（自动内嵌载荷）
```

セルフチェック：`启点启动管理器.exe --selftest` は 4 種類のテスト項目を実際に作成／無効化／有効化／削除し、selftest.log を書き出します。

## 互換性

| OS | 状態 | 備考 |
| --- | --- | --- |
| Windows 11 / 10 | 完全対応 | ライト／ダーク テーマ、タスク スケジューラの読み書き、既定で highestAvailable。管理者アカウントなら手動昇格は不要 |
| Windows 8.1 / 8 | 完全対応 | 同上、OS レベルの差異なし |
| Windows 7 SP1 | 対応 | .NET Framework 4.x が必要（Windows Update の通常のロールアップに含まれます。標準搭載の 3.5.1 では不足） |

詳細は docs/兼容性说明.md を参照してください。

## ディレクトリ構成

```
src/Core/     スキャンと管理：レジストリ、スタートアップ フォルダー、タスク スケジューラ、ホスト起動、列挙／アイコン／署名、JSON、設定
src/UI/       WPF 画面：MainWindow.xaml（実行時に XamlReader で読み込み）、Shell コントローラー、ダイアログ、テーマ
src/Tools/    セルフテストのケース
src/Setup/    インストーラー（WinForms 自作描画、メイン プログラムを内蔵）
_probe/       開発用プローブと描画スクリーンショット
```

## 支援について

启点が起動項目の手間を省くお手伝いができたなら、QR コードから支援をお送りください。金額はお任せしますが、その気持ちが何より大事です。プロジェクトは今後も無償でオープンソースのままです。

<img src="_assets/reward.png" alt="赞赏二维码" width="360"/>

同じ QR コードはアプリの「バージョン情報 → プロジェクト情報」ページにも内蔵されています。

## ライセンス

MIT License、全文は [LICENSE](LICENSE) にあります。著作権表示とライセンス原文を残せば、利用・改変・再配布、商用利用も自由です。

**設計と実装**：DeepSeek（Little Code Sauce） · WorkBuddy · **テストと検収**：JujuMLQwQ

> v1.13.1 以前は DeepSeek が単独で開発。v1.14.0 以降は DeepSeek と WorkBuddy が共同で推進し、JujuMLQwQ がテストと検収を担当しています。

プロジェクト ホーム：[GitHub](https://github.com/JujuMLQwQ) · jujuawa@qq.com · [B 站](https://space.bilibili.com/1756877573)

## スター数の推移

[![Star History Chart](https://api.star-history.com/svg?repos=JujuMLQwQ/QiDian-Startup-Manager&type=Date&theme=dark)](https://star-history.com/#JujuMLQwQ/QiDian-Startup-Manager&Date)

図は [star-history.com](https://star-history.com) が日次で描画します。表示が遅い／読み込めない場合は、図をクリックして対話版を開いてください。
