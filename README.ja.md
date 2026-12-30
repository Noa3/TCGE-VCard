[English](README.md) · [Deutsch](README.de.md) · [Español](README.es.md) · **日本語** · [简体中文](README.zh-CN.md)

# TCGE VCard

<img src="docs/screenshots/ja/table.webp" width="960" height="540" alt="3Dのコンサートステージで行われるVCardの対戦。フィールドと手札にVTuberのカードが並んでいる。">

推しのVTuberをフィールドへ！ VTuberトレーディングカードゲーム「VCard」をPCとAndroidで。ボットや友だちとの対戦、遊べるレッスン、デッキ工房、動くホロカードが楽しめます。

**ブラウザで遊ぶ:** https://noa3.github.io/TCGE-VCard/play/ – インストール不要で、レッスンとボット戦をそのまま遊べます。オンライン対戦、3Dステージ、デッキ工房はアプリ版のみです。

[![トレーラーを見る](docs/screenshots/ja/presentation.webp)](https://noa3.github.io/TCGE-VCard/ja/#video)

**[トレーラーを見る](https://noa3.github.io/TCGE-VCard/ja/#video)**

**全549枚のカードを実装、すべてプレイ可能.** カードの効果もルールの処理もゲームにおまかせ。あなたは勝つことに集中するだけ。

**ダウンロード：** [最新リリース](https://github.com/Noa3/TCGE-VCard/releases/latest)に Windows, macOS, Linux, Android 向けのパッケージがあり、それぞれに SHA-256 チェックサムが付いています。

- **Windows** – 動作環境: Windows 10 以降（64 ビット）、Direct3D 12 または Vulkan 1.0 対応のグラフィックス. Windows版のパッケージには署名がありません。Windows SmartScreen に「WindowsによってPCが保護されました」と表示された場合は、「詳細情報」を選んでから「実行」を押してください。
- **macOS** – 動作環境: Intel Mac は macOS 12 以降、Apple シリコン搭載 Mac は macOS 13 以降、Metal 3 対応のグラフィックス. macOS版のパッケージは Apple の公証を受けていないため、初回起動は macOS に止められます。その後「システム設定」>「プライバシーとセキュリティ」を開き、「このまま開く」を選んでください。macOS 14 までは、control キーを押しながらアプリをクリックして「開く」を選ぶだけで起動できます。
- **Linux** – 動作環境: 2019 年以降の Linux ディストリビューション（64 ビット）、Vulkan 1.0 対応のグラフィックス. アーカイブを展開し、中のプログラムを起動してください。
- **Android** – 動作環境: Android 9 以降、Vulkan 1.0 対応のグラフィックス. 初回のみ、ブラウザまたはファイルマネージャーにアプリのインストールを許可するか Android が確認します。このインストールのために許可してください。

プロジェクトページ：https://noa3.github.io/TCGE-VCard/ja/

## スクリーンショット

### さあ、開演

会場が暗くなり、スポットライトがステージを照らすと、あなたのVTuberがスターのように登場します。

<img src="docs/screenshots/ja/entrance.webp" width="960" height="540" alt="暗いステージの上でスポットライトを浴びるVCardのVTuberカード。名前とPower Levelが表示されている。">

### 決着の瞬間

2人のVTuberが激突。Power Levelの高いほうが勝ち、会場が沸き上がります。

<img src="docs/screenshots/ja/combat.webp" width="960" height="540" alt="2枚のVCard VTuberカードが激突。勝者のPower Levelが輝き、敗者は後ろへ下がる。">

### デッキを輝かせよう

Rare、Ultra Rare、Secret Rare、Paradox、World。特別なバージョンのカードをデッキに入れて、動くホロ演出を楽しもう。

<img src="docs/screenshots/ja/foils.webp" width="960" height="540" alt="ステージの前に扇状に広げられた、ホロ効果付きのVCardカード5枚。">

### ワールドがステージを変える

ワールドカードを出すと、会場全体がその世界に変わります。沈んだ都市から黄金の門まで、42のワールドにそれぞれの景色があります。

<img src="docs/screenshots/ja/worlds.webp" width="960" height="540" alt="溶岩、深海、祭り、ネオン街。4つのワールドステージで行われるVCardの対戦。">

### 効果をつなげて逆転

Snap、Lock、Passive、Echo。カードの効果をつなげて、たった一手で流れを変えよう。

<img src="docs/screenshots/ja/decision.webp" width="960" height="540" alt="VCardの対戦で選んだカード。丸いシンボルとカードの全文が表示されている。">

### 549枚のカード。自分だけのデッキ。

デッキ工房で検索、絞り込み、組み合わせ。用意された4つのデッキですぐに始めることもできます。

<img src="docs/screenshots/ja/workshop.webp" width="960" height="540" alt="カードカタログが表示された VCard のデッキ工房。">

### かんたんに覚えられる

劣勢で、残りは1ターン。逆転の方法を、レッスンが実際のテーブルで教えます。

<img src="docs/screenshots/ja/lesson.webp" width="960" height="540" alt="VCard の最初のレッスン。テーブルで次の一手をヒントが説明しています。">

### いつでも始められる

対戦、レッスン、デッキ工房、リプレイ。選んですぐにプレイ。

<img src="docs/screenshots/ja/menu.webp" width="960" height="540" alt="夜の無人のステージを背景に、イラスト付きのタイルが並ぶ VCard のメインメニュー。">

## ビルドとテスト

.NET 10 SDK と .NET 8 ランタイムが必要です（ライブラリのターゲットは `net8.0`）。ゲーム本体は .NET 版の [GodotN 4.9](https://github.com/Noa3/Godot-Noa) で開きます。`src/TCGEngine.Client/project.godot` をインポートし、ビルドして実行してください。

```bash
dotnet build TCGE-VCard.slnx
dotnet test tests/TCGEngine.Tests/TCGEngine.Tests.csproj --filter "FullyQualifiedName~TCGEngine.Tests.VCard"
```

専用サーバー：`tools/edition/server/publish-server.sh <出力フォルダー>`（対応プラットフォームはスクリプト内に記載）。

## コントリビュート

`CONTRIBUTING.md` をお読みください。変更はプルリクエストで受け付け、Noa3 がすべてを確認します。

## ライセンス

`LICENSE.md` を参照してください。プレイ、コードの研究、貢献は自由です。AI システムによるこのプロジェクトの学習、複製、逆コンパイルは禁止されています。

正式なライセンスは英語の `LICENSE.md` のみです。この翻訳は内容を理解するための参考です。

VCardとそのカードの権利は、発行元とアーティストに帰属します。本作はファンによるプロジェクトです。ダウンロードにカード画像は含まれません。同意すると発行元から読み込まれ、それまではすべてのカードがゲーム独自の絵柄で表示されます。

すべての権利は Noa3 に帰属します。テキスト・データマイニングおよび AI の学習への利用を禁じます（EU 指令 2019/790 第4条第3項）。
