# HzAudioTray

Windows のタスクトレイに常駐して、メインディスプレイのリフレッシュレートと既定のサウンド出力先 (スピーカーかヘッドホンか) を表示する小さなアプリ。メニューから出力先、解像度、リフレッシュレートを切り替えられる。

## 機能

- トレイアイコンを 2 つ表示する
  - 1 つ目にメインディスプレイのリフレッシュレートを、上段に数字 (整数に丸めた値)、下段に `Hz` の 2 行で描画する。値が取れないときは `?` だけを描く
  - 2 つ目に既定の再生デバイスの種類を、スピーカーかヘッドホンの記号で描画する。ヘッドホンとヘッドセットはヘッドホン、それ以外 (HDMI / DisplayPort のモニターなどを含む) はスピーカーとして描く。再生デバイスがないときは `?` を描く
- ツールチップに既定の再生デバイス名と、全ディスプレイのリフレッシュレート (メインが先頭) を表示する (どちらのアイコンも同じ)
- どちらのアイコンでも、左クリックまたは右クリックするとメニューを開く。一番上にはアプリ名 (HzAudioTray) を表示する
  - 出力: 既定の再生デバイス名。サブメニューで有効な再生デバイスを選ぶと既定を切り替える。サウンド設定も開ける
  - ディスプレイごとの名前とリフレッシュレート (59.94 Hz のような端数も表示)。サブメニューで解像度とリフレッシュレートを変更できる。ディスプレイの詳細設定も開ける
  - Windows の起動時に実行: サインイン時の自動起動を切り替える
  - HzAudioTray について: バージョン、著作権、ライセンス、GitHub のリポジトリへのリンクを表示する
  - 終了
- 解像度やリフレッシュレートを変えると「この設定を維持しますか？」を表示する。15 秒以内に「変更を維持する」を押さなければ元に戻す (Enter キーと Esc キーも元に戻す側)
- 出力先の切り替えは Core Audio の通知で、ディスプレイ設定の変更は WM_DISPLAYCHANGE で検知する。通知の取りこぼしに備えて 5 秒ごとにも確認する
- タスクバーのライト / ダークに合わせて文字と記号の色を切り替える

## 動作環境

- Windows 10 / 11
- .NET Framework 4.8 (Windows に標準で入っているので追加インストールは不要)

## インストールと更新

PowerShell で次の 1 行を実行すると、最新のリリースを `%LOCALAPPDATA%\Programs\HzAudioTray` にインストールして起動する。更新するときも同じ 1 行でよい。

```powershell
irm https://raw.githubusercontent.com/masanorih/hz-audio-tray/main/install.ps1 | iex
```

`install.ps1` は次のことを行う。

- GitHub Releases から最新のリリースの zip をダウンロードする。同じバージョンがインストール済みなら何もしない (起動していなければ起動する)
- 起動中の HzAudioTray を終了し、ファイルを上書きしてから起動し直す
- 新しくインストールしたときは、サインイン時に自動で起動するよう登録する。更新のときは、登録済みの場合だけ登録をインストール先に合わせ、未登録ならそのままにする

オプションを付けるときは、スクリプトを保存してから実行する。

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1 -Version 0.1.0
```

| オプション          | 内容                                                             |
| ------------------- | ---------------------------------------------------------------- |
| `-Version <x.y.z>`  | インストールするバージョン。省略すると最新のリリース             |
| `-InstallDir <dir>` | インストール先。省略すると `%LOCALAPPDATA%\Programs\HzAudioTray` |
| `-NoAutoStart`      | 自動起動の登録をしない (登録済みの内容も変えない)                |
| `-Force`            | 同じバージョンがインストール済みでも入れ直す                     |

アンインストールするときは、メニューで「Windows の起動時に実行」をオフにしてから終了し、インストール先のフォルダを削除する。

## 手動でのインストール

1. [Releases](https://github.com/masanorih/hz-audio-tray/releases) から `HzAudioTray-vX.Y.Z.zip` をダウンロードする
2. zip を展開し、`HzAudioTray.exe`、`HzAudioTray.exe.config`、`HzAudioTray.Core.dll` を同じフォルダに置く (例: `%LOCALAPPDATA%\Programs\HzAudioTray`)
3. `HzAudioTray.exe` を起動する

exe には署名をしていないので、初めて起動するときに「Windows によって PC が保護されました」と表示されることがある。「詳細情報」を押してから「実行」を押すと起動できる。展開する前に zip のプロパティで「許可する」にチェックを入れておくと、この表示は出ない。

自動起動は `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` に登録する。exe を別の場所へ移したら、メニューから登録し直す。

## 使い方

- タスクトレイのアイコンを左クリックまたは右クリックするとメニューが開く
- Windows 11 では新しいトレイアイコンが隠れたインジケーター (タスクバーの `^`) に入る。常に表示したいときは、アイコンをタスクバーへドラッグするか、「設定 > 個人用設定 > タスクバー > その他のシステム トレイ アイコン」で HzAudioTray をオンにする。HzAudioTray のアイコンは 2 つあり、それぞれオンにする必要がある
- 2 つのアイコンの並び順はアプリからは決められない。リフレッシュレートの右に出力デバイスを並べたいときは、ドラッグで並べ替える (Windows が並び順を覚える)

## 注意点

- G-SYNC / FreeSync や Windows 11 の動的リフレッシュレートで周波数が変動しているときは、その瞬間の値ではなく設定値を表示する
- 表示する出力デバイスは、Windows のサウンド設定で選んだ既定の再生デバイス (コンソール ロール) である
- スピーカーかヘッドホンかは、ドライバが申告するデバイスの種類 (エンドポイントのフォームファクター) で決める。USB DAC やアンプにヘッドホンをつないでいる場合など、Windows がヘッドホンと認識していないときはスピーカーとして描く
- 二重起動はしない (2 つ目は何もせずに終了する)
- 出力先の切り替えには、Windows が公開していない IPolicyConfig インターフェイスを使う。将来の Windows で使えなくなった場合は、切り替え時にメッセージを表示する
- 出力先の切り替えで変わるのは「コンソール」と「マルチメディア」の既定デバイスで、Windows の設定画面と同じ。通信用の既定デバイスは変えない
- リフレッシュレートの一覧は、DXGI で取った正確な値で 59.94 Hz、119.88 Hz のように表示する。DXGI で値を 1 つに決められないときは、EnumDisplaySettings の整数値 (59.94 Hz なら 59 Hz) のまま表示する
- 表示モードは、まずレジストリに保存せずに切り替え、「変更を維持する」を押したときだけ保存する。確認中にアプリが落ちても、保存済みの元の設定は残る

## プロジェクト構成

- `src/HzAudioTray.Core`: 表示文字列の組み立て、出力デバイスの種類の判定、状態比較、表示モード一覧の整理 (Windows API に依存しない)。`net48` と `net10.0` の両方を対象にする
- `src/HzAudioTray`: トレイアプリ本体 (`net48`, WinForms)
  - `AudioDeviceMonitor.cs`: Core Audio で再生デバイスの一覧と既定のデバイス (名前と種類) を取得し、変更を通知する。既定の切り替えも行う
  - `DisplayConfigReader.cs`: QueryDisplayConfig でリフレッシュレートを取得する。失敗時は EnumDisplaySettings を使う
  - `DisplayModeService.cs`: 表示モードの列挙、試験、一時的な切り替え、保存、元に戻す処理
  - `DxgiModeReader.cs`: DXGI で表示モードを列挙し、リフレッシュレートを分数のまま取得する
  - `KeepDisplaySettingsDialog.cs`: 表示モード変更後の確認ダイアログ
  - `TrayIconRenderer.cs`: 数字と出力デバイスの記号を透明背景のアイコンに描画する
  - `TrayApplicationContext.cs`: トレイアイコン、メニュー、更新タイミングの管理
  - `AboutDialog.cs`、`AppInfo.cs`: 「HzAudioTray について」のダイアログと、そこに出すアプリの情報
  - `ShellLauncher.cs`: 設定画面や URL を既定のアプリで開く
  - `StartupRegistration.cs`: 自動起動の登録と解除
- `tests/HzAudioTray.Core.Tests`: Core の xUnit テスト

## ビルド

.NET SDK 10 があれば Windows / Linux / WSL のどこでもビルドできる。.NET Framework 向けの参照アセンブリは NuGet から自動で取得される。

使う SDK は `global.json` で決めている。10.0.404 以上の 10.0 系 SDK のうち、インストール済みで一番新しいものを使う (`rollForward: latestFeature`)。GitHub Actions も同じ `global.json` から SDK を選ぶ。

```sh
dotnet test HzAudioTray.slnx
dotnet build src/HzAudioTray/HzAudioTray.csproj -c Release
```

成果物は `src/HzAudioTray/bin/Release/net48/` に出力される。

## リリース

GitHub Actions (`.github/workflows/build.yml`) が、`main` への push と pull request でビルドとテストを行う。`v` で始まるタグを push すると、さらに exe などを zip にまとめて GitHub Releases に添付する。

1. `Directory.Build.props` の `Version` を新しいバージョンにしてコミットし、`main` に push する
2. 同じバージョンに `v` を付けたタグを push する。タグと `Version` が一致しないとリリースは作られない

```sh
git tag v0.1.0
git push origin v0.1.0
```

## ライセンス

MIT License。詳しくは `LICENSE` を参照。
