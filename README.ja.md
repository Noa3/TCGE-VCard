[English](README.md) · [Deutsch](README.de.md) · [Español](README.es.md) · **日本語** · [简体中文](README.zh-CN.md)

# TCGE VCard

<img src="docs/screenshots/ja/table.webp" width="960" height="540" alt="コンサートステージ上の VCard の試合。両プレイヤーのカードが床に並び、手札が画面の下端にあります。">

VTuber トレーディングカードゲーム「VCard」のパソコン用ゲームです。夜のコンサートステージで、ボットやネットワーク越しの友達と対戦できます。2つのレッスンとデッキ工房も備えています。

[![紹介動画を見る](docs/screenshots/ja/presentation.webp)](https://noa3.github.io/TCGE-VCard/ja/#video)

**[紹介動画を見る](https://noa3.github.io/TCGE-VCard/ja/#video)**

全 549 種中 543 種のカードが、印刷されたテキストどおりに動作します。 カード名ごとに数えています。印刷されたテキストがすべて処理される場合にのみ、そのカードを数えます。

**ダウンロード：** [最新リリース](https://github.com/Noa3/TCGE-VCard/releases/latest)に Windows, macOS, Linux, Android 向けのパッケージがあり、それぞれに SHA-256 チェックサムが付いています。

- **Windows** – 動作環境: Windows 10 以降（64 ビット）、Direct3D 12 または Vulkan 1.0 対応のグラフィックス. Windows版のパッケージには署名がありません。Windows SmartScreen に「WindowsによってPCが保護されました」と表示された場合は、「詳細情報」を選んでから「実行」を押してください。
- **macOS** – 動作環境: Intel Mac は macOS 12 以降、Apple シリコン搭載 Mac は macOS 13 以降、Metal 3 対応のグラフィックス. macOS版のパッケージは Apple の公証を受けていないため、初回起動は macOS に止められます。その後「システム設定」>「プライバシーとセキュリティ」を開き、「このまま開く」を選んでください。macOS 14 までは、control キーを押しながらアプリをクリックして「開く」を選ぶだけで起動できます。
- **Linux** – 動作環境: 2019 年以降の Linux ディストリビューション（64 ビット）、Vulkan 1.0 対応のグラフィックス. アーカイブを展開し、中のプログラムを起動してください。
- **Android** – 動作環境: Android 9 以降、Vulkan 1.0 対応のグラフィックス. 初回のみ、ブラウザまたはファイルマネージャーにアプリのインストールを許可するか Android が確認します。このインストールのために許可してください。

プロジェクトページ：https://noa3.github.io/TCGE-VCard/ja/

## スクリーンショット

### カードの上で選ぶ

行動できるカードが光ります。ゲームから質問があると、選べる答えがカードとして表示されます。

<img src="docs/screenshots/ja/decision.webp" width="960" height="540" alt="VCard の試合中の選択場面。選べるカードが横に並んでいます。">

### 遊びながら覚える

レッスンでは、自分でプレイしながら一つひとつの手順を説明します。

<img src="docs/screenshots/ja/lesson.webp" width="960" height="540" alt="VCard の最初のレッスン。テーブルで次の一手をヒントが説明しています。">

### デッキ工房

カタログを検索してデッキを組み、次の試合のために保存できます。

<img src="docs/screenshots/ja/workshop.webp" width="960" height="540" alt="カードカタログが表示された VCard のデッキ工房。">

### 試合結果

試合が終わると勝者が表示され、すぐに次の試合を始められます。

<img src="docs/screenshots/ja/result.webp" width="960" height="540" alt="VCard の試合後の結果画面。">

### メニュー

試合、レッスン、デッキ工房、リプレイ。すべてひとつのメニューから始まります。

<img src="docs/screenshots/ja/menu.webp" width="960" height="540" alt="夜の無人のステージを背景に、イラスト付きのタイルが並ぶ VCard のメインメニュー。">

## ビルドとテスト

.NET 10 SDK と .NET 8 ランタイムが必要です（ライブラリのターゲットは `net8.0`）。ゲーム本体は .NET 版の Godot 4.8 で開きます。`src/TCGEngine.Client/project.godot` をインポートし、ビルドして実行してください。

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

VCard とそのカードの権利は、発行元とイラストレーターに帰属します。このゲームにはカード画像は含まれていません。各カードは独自に描いたカード面で表示され、画像はプレイヤーが求めたときにだけ取得されます。

すべての権利は Noa3 に帰属します。テキスト・データマイニングおよび AI の学習への利用を禁じます（EU 指令 2019/790 第4条第3項）。
