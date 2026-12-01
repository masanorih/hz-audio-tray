# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 概要

Windows のタスクトレイに常駐し、メインディスプレイのリフレッシュレートと既定のサウンド出力 (名前と、スピーカーかヘッドホンか) を表示する WinForms アプリ。メニューから出力デバイス、解像度、リフレッシュレートを切り替えられる。利用者向けの説明は `README.md` にある。

編集とビルドは WSL / Linux 上で行い、動作は Windows の実機で確かめる。

## コマンド

`dotnet` が PATH にない環境 (SDK を `~/.dotnet` に入れた場合など) では、先に次を実行する。

```sh
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
```

```sh
dotnet build HzAudioTray.slnx -c Release   # 全プロジェクトのビルド (CI と同じ)
dotnet test HzAudioTray.slnx               # 単体テスト (Core のみ。net10.0 で実行される)
dotnet test tests/HzAudioTray.Core.Tests --filter "FullyQualifiedName~DisplayModeCatalogTests.RefreshRateOf"
```

- 成果物は `src/HzAudioTray/bin/Release/net48/` の `HzAudioTray.exe`、`HzAudioTray.exe.config`、`HzAudioTray.Core.dll` の 3 つ
- SDK は `global.json` で 10.0 系 (10.0.404 以上) に固定している。CI も同じファイルから SDK を選ぶ
- リンターや整形ツールの設定はない

## リリース

`.github/workflows/build.yml` が `main` への push と pull request でビルドとテストを行い、`v*` タグの push で zip (exe、config、Core DLL、LICENSE、README) を GitHub Releases に添付する。

1. `Directory.Build.props` の `Version` を上げてコミットし、`main` に push して CI が通るのを待つ
2. `v<Version>` のタグを push する。タグと `Version` が一致しないと CI が失敗する

`install.ps1` は GitHub の最新リリースを取得してインストール / 更新するスクリプト (使い方は README)。

## 構成

- `src/HzAudioTray.Core` (`net48;net10.0`): Windows API に依存しない部分。表示文字列と出力デバイスの種類の判定 (`StatusFormatter`)、状態の比較 (`StatusSnapshot`)、表示モード一覧の整理と周波数の対応づけ (`DisplayModeCatalog`)。判断を含むロジックはできるだけここに置き、`tests/HzAudioTray.Core.Tests` (xUnit) でテストする
- `src/HzAudioTray` (`net48`, WinForms): Win32 / COM / UI の層。単体テストはなく、Windows の実機で確かめる
- `net48` にしているのは、Windows 10 / 11 に標準で入っていて利用者が何もインストールせずに済むため。Linux の SDK でも参照アセンブリを NuGet から取ってビルドできる

### 状態の取得と更新

中心は `TrayApplicationContext`。

- 状態は `DisplayConfigReader` (QueryDisplayConfig で分数のリフレッシュレート。失敗時は EnumDisplaySettings の整数) と `AudioDeviceMonitor` (Core Audio。既定デバイスの名前と `PKEY_AudioEndpoint_FormFactor`) から取り、`StatusSnapshot` にまとめる
- 変化は Core Audio の `IMMNotificationClient`、`SystemEvents.DisplaySettingsChanged`、`SystemEvents.UserPreferenceChanged` (タスクバーの明暗) で検知し、300 ms のデバウンスでまとめる。取りこぼし対策に 5 秒ごとにも確認し、スナップショットが前回と同じなら何もしない
- メインディスプレイは、デスクトップ座標の原点 (0, 0) にあるソースで判定する

### トレイアイコン

- `NotifyIcon` を 2 つ使う。リフレッシュレート (数字と単位) と、出力デバイスの種類 (スピーカーかヘッドホンの記号)。ツールチップとメニューは共通
- WinForms の `NotifyIcon` は作った順に ID が振られ、Windows はその ID で表示 / 非表示の設定を覚えている。既存の設定がずれないよう、リフレッシュレートのアイコンを先に作る
- スピーカーかヘッドホンかは `StatusFormatter.AudioIconKind` で決める。ヘッドホンとヘッドセットはヘッドホン、それ以外 (種類が取れないときを含む) はスピーカー
- 記号は Segoe Fluent Icons (なければ Segoe MDL2 Assets) の字形を使う。16 px の格子に合わせて作られているので、em をアイコンの一辺にして拡大縮小せず、位置を整数ピクセルに揃えて描く (縮めると 16 px で線がにじむ)

### メニュー

- サブメニューは開くとき (`DropDownOpening`) に中身を作り直す。矢印を出すため、閉じている間は仮の項目を 1 つ入れておく
- メニューを開いている間に状態が変わったら、閉じてから作り直す。クリックされた項目を先に消さないよう `SynchronizationContext.Post` で後回しにする。メニュー項目の Click からダイアログを出したりモードを変えたりするときも Post を通す
- 左クリックでもメニューを出すため、`NotifyIcon` の非公開メソッド `ShowContextMenu` をリフレクションで呼んでいる
- .NET Framework の `NotifyIcon.Text` は 63 文字を超えると例外になる。ツールチップは `StatusFormatter.BuildTooltip` で切り詰める

### 解像度とリフレッシュレートの変更

`DisplayModeService` と `KeepDisplaySettingsDialog` で、次の順に行う。確認中にアプリが落ちても保存済みの元の設定が残るようにするための順序なので、崩さない。

1. `CDS_TEST` で適用できるか確かめる
2. レジストリに保存せずに切り替える
3. 確認ダイアログを出す
4. 維持なら `CDS_UPDATEREGISTRY | CDS_NORESET` で保存し、それ以外 (15 秒の時間切れ、Enter、Esc を含む) なら保存済みの設定に戻す

### リフレッシュレートの表示

EnumDisplaySettings は 59.94 Hz を 59 のように整数でしか返さない。モードの切り替えにはこの整数を使い、表示だけを正確な値にしている。

- 正確な値は DXGI (`DxgiModeReader` の `GetDisplayModeList`) から取り、`DisplayModeCatalog.RefreshRateOf` で整数と対応づける。切り捨てて一致する値を優先し、なければ四捨五入で一致する値を使う。表示上の値が 1 つに決まらなければ整数のまま出す
- 今のモードは QueryDisplayConfig の値を優先する (メインメニューやツールチップの表示と揃えるため)

### COM / P/Invoke

- `src/HzAudioTray/Native/` の COM インターフェイスは vtable の順序が重要なので、使わないメソッドも宣言順のまま残している (引数は省略)
- 出力デバイスの切り替えは非公開の `IPolicyConfig` を使う。変えるのはコンソールとマルチメディアの役割だけ (Windows の設定画面と同じ)

### 複数の場所が前提を共有しているもの

- 自動起動は HKCU の Run キーに、値の名前 `HzAudioTray`、データ `"<exe のフルパス>"` で登録する。`StartupRegistration` と `install.ps1` の両方がこの形式を前提にしているので、変えるときは両方を直す
- 二重起動は `Program` の名前付きミューテックスで防いでいる。`install.ps1` が更新前に全プロセスを止めるのはこのため
- バージョンは `Directory.Build.props` の `Version` だけで決める。About には SDK が作る情報バージョン (`0.2.0+<コミットハッシュ>`) を `StatusFormatter.FormatVersion` で整形して出す。`install.ps1` は exe の ProductVersion の `+` より前でインストール済みの版を判定する

## Windows での確認

- WSL からは `powershell.exe -NoProfile -ExecutionPolicy Bypass -File 'C:\...\script.ps1'` で Windows 側のスクリプトを実行できる
- ビルドした exe は `\\wsl.localhost\...` から直接使わず、Windows のローカルフォルダ (`%TEMP%` の下など) にコピーしてから使う。ネットワーク上の場所とみなされて `Assembly.LoadFrom` が拒否される
- 常駐中の exe はロックされているので、止めてからコピーする。強制終了するとトレイに古いアイコンが残るが、マウスを乗せれば消える
- Windows PowerShell 5.1 は BOM なしの UTF-8 を ANSI (日本語環境では CP932) として読むので、`.ps1` は ASCII だけで書く (`install.ps1` も同じ)
- 内部クラスは、PowerShell から `HzAudioTray.Core.dll` と exe を `Assembly.LoadFrom` で読み込み、リフレクションで呼べる。画面や音を変えずに確かめる方法は次のとおり
  - 表示モード: `DisplayModeService.Test` (`CDS_TEST`) で適用できるかだけを試す
  - 出力デバイス: 今の既定デバイスの ID で `SetDefaultOutput` を呼ぶ (実際には何も変わらない)。名前と種類は `AudioDeviceMonitor.GetDefaultOutput` で読める
  - アイコン: `TrayIconRenderer.RenderBitmap` / `RenderAudioBitmap` の結果を PNG に保存する
  - ダイアログ: 非表示のまま `Control.CreateControl(bool)` (internal) を `true` で呼んで子コントロールのハンドルを作り、`DrawToBitmap` で画像にする
- 実際の切り替えやメニューの見た目は、利用者にメニューから試してもらう

## 書き方

- コードのコメントとドキュメントは日本語で書く。UI の文言も日本語 (です / ます調)
