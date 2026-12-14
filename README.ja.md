# 启点 · スタートアップマネージャー（QiDian Startup Manager）

> [简体中文](README.md) · [English](README.en.md) · **日本語** · [한국어](README.ko.md) · [Русский](README.ru.md) · [繁體中文](README.zh-TW.md) · [Deutsch](README.de.md)

Windows の自動起動項目を一か所で管理するツールです。Windows の起動位置はレジストリの Run キー、スタートアップ フォルダー、タスク スケジューラのログオン／起動トリガー、起動時に自動開始される Windows サービスと分散しています。启点はそれらをすべて一つの一覧に集約し、さらに**第五の起動元「ホスト起動」**を追加します。これは启点自身のデーモンが、利用者が設定した遅延順に従ってプログラムを起動する仕組みです。

> バージョン 1.25.7 · 単一ファイル exe · サードパーティ依存なし · Windows 7 SP1 / 8 / 8.1 / 10 / 11 対応 · 簡体字中国語 / 繁体字中国語 / English / 日本語 / 한국어 / Русский / Deutsch を内蔵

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

現在の **v1.25.7**：**インストーラー 1 ページ目に誤ったインストール先が出る不具合を修正**（既定フォルダーを直書きしていたため実際のインストール先と食い違っていました。2 ページ目で実際に使うフォルダーを映し、概要に戻る・参照で変更・事前指定の各場合も同期）、**閉じるボタンのホバー背景と ✕ を再び中央揃えに**（座標差 4px、実測 3px）、**一覧どうしの切替にも登場アニメーションを追加**（サイドバーのソース・絞り込みチップ・グループ選択は「設定 → 一覧」と同じアニメーション設定に従います）、**七言語の全面点検で重なりと切れを修正**（ロシア語ラベルがドロップダウンに被る、長いパスが途中で切れる、新規インストール時の大きな空白。追加したインストーラー 2 語と「バージョン情報」3 語はいずれも七言語へ翻訳済み）、**変更はレイアウト・描画座標・文言の参照元統一・アニメーション配線のみ**（依存追加なし、`src/app.manifest` 不変、ファイル削除なし、レジストリ書き込みなし、実機インストール不変）、3 種ビルド・検証コピー・自己検査・七言語専用検査・両形態すべて緑。

前版の **v1.25.6**：**トレイの「更新を確認」を押すとメニューが即座に閉じ、「確認中…」が状態列に一切表示されない実バグを修正**（v1.25.4 の「結論までメニューを保持する」設計は実機で一度も動作していなかった）、**実機でクリックから 34 ms で「確認中…」を確認**（その後「最新 v1.25.6」の終態、メニューは約 1.7 秒で自動的に閉じる＝最短 1.5 秒＋終態 600 ms の設計どおり）、**二つの根本原因を修正**（Absolute モードのオフセット適用前にメニュー矩形を測っていたため、メニュー内のクリックがグローバルフックに「外側クリック」と誤判定された点、および `StaysOpen=true` でも WPF の `MenuItem.OnClick` が親 ContextMenu を閉じる点）、**変更は `PlaceMenu` と `Item` の二箇所のみ**（絶対 DIP 座標からデバイスピクセル矩形を直接算出＋.NET 4.0 以降の框架標準 `StaysOpenOnClick`、Win7 SP1 の対応下限を維持）、**ファイル削除・レジストリ書き込み・実機インストール変更なし**、自己検査／七語プローブ／両形態／翻訳 100% 監査すべて緑。

> この版では、ブラックボックス（実際の描画／隔離環境でのインストール・更新・修復・アンインストール／7 言語プローブ）、ホワイトボックス（純粋関数のセルフテスト）、グレーボックス（実際のウィンドウ形状の計測 ＋ ウィザード複数ページのスクリーンショット）という三層のセルフチェックを一通り実行し、変更前のソース スナップショットと照合しました。詳しくは [CHANGELOG.md](CHANGELOG.md) を参照してください。

> トレイ アイコンはプログラムが自動的に表示を昇格させます（自身のパスの `IsPromoted=1` を書き込んで再登録）。Windows の「その他のシステム トレイ アイコン」設定を手で開く必要はなく、解凍先のフォルダーを変えても同じように処理されます。

| バージョン | 主な変更 |
| --- | --- |
| v1.25.7 | インストーラー概要のフォルダー不一致、閉じるボタンの背景と ✕ のずれ、一覧間遷移アニメーション欠落を修正。七言語の重なり・パス切れ・空白も解消。ビルド・自己検査・七言語プローブ・両形態すべて緑 |
| v1.25.6 | 実機で見つかったトレイメニュー保持不具合を修正：絶対座標からの矩形直算＋`StaysOpenOnClick`。「確認中…」34 ms、約 1.7 秒で自動収納。自己検査・七語プローブ・両形態・翻訳監査すべて緑 |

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
