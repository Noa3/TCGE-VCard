[English](README.md) · [Deutsch](README.de.md) · [Español](README.es.md) · [日本語](README.ja.md) · **简体中文**

# TCGE VCard

<img src="docs/screenshots/zh-Hans/table.webp" width="960" height="540" alt="演唱会舞台上的一场 VCard 对局：双方的卡牌摆在台面上，手牌位于画面下方。">

VTuber 集换式卡牌游戏 VCard 的电脑版：在夜晚的演唱会舞台上与机器人对战，或通过网络与好友对战，另有两节教程和一个套牌工坊。

[![观看介绍视频](docs/screenshots/zh-Hans/presentation.webp)](https://noa3.github.io/TCGE-VCard/zh-Hans/#video)

**[观看介绍视频](https://noa3.github.io/TCGE-VCard/zh-Hans/#video)**

549 种卡牌中，有 543 种完全按照卡面文字运作。 按卡名计数：只有卡面上的全部文字都能执行，这张卡才计入。

**下载：**[最新版本](https://github.com/Noa3/TCGE-VCard/releases/latest)提供 Windows, macOS, Linux, Android 安装包，每个都附有 SHA-256 校验和。

- **Windows** – 系统要求: Windows 10 或更高版本（64 位）；支持 Direct3D 12 或 Vulkan 1.0 的显卡. Windows 安装包没有数字签名。Windows SmartScreen 可能会提示“Windows 已保护你的电脑”：请点击“更多信息”，再点击“仍要运行”。
- **macOS** – 系统要求: Intel Mac 需 macOS 12 或更高版本，Apple 芯片 Mac 需 macOS 13 或更高版本；支持 Metal 3 的显卡. macOS 安装包未经过 Apple 公证，因此首次启动会被 macOS 拦下。之后请打开“系统设置”>“隐私与安全性”，选择“仍要打开”。在 macOS 14 及更早版本上，按住 Control 键点按应用并选择“打开”即可。
- **Linux** – 系统要求: 2019 年或之后发布的 Linux 发行版（64 位）；支持 Vulkan 1.0 的显卡. 解压压缩包，然后运行其中的程序。
- **Android** – 系统要求: Android 9 或更高版本；支持 Vulkan 1.0 的图形处理器. Android 会询问一次是否允许浏览器或文件管理器安装应用，请为本次安装授予权限。

项目主页：https://noa3.github.io/TCGE-VCard/zh-Hans/

## 截图

### 直接在卡牌上做决定

可以行动的卡牌会亮起。游戏提问时，可选的答案会以卡牌的形式列出。

<img src="docs/screenshots/zh-Hans/decision.webp" width="960" height="540" alt="VCard 对局中的一次选择：可选的卡牌并排展示。">

### 边玩边学

教程会在你亲手操作的同时讲解每一步。

<img src="docs/screenshots/zh-Hans/lesson.webp" width="960" height="540" alt="VCard 第一节教程：提示在牌桌上讲解下一步怎么走。">

### 套牌工坊

搜索卡牌目录、组建套牌，并保存下来留到下一局使用。

<img src="docs/screenshots/zh-Hans/workshop.webp" width="960" height="540" alt="显示卡牌目录的 VCard 套牌工坊。">

### 对局结果

对局结束后可以看到谁赢了，并且马上再来一局。

<img src="docs/screenshots/zh-Hans/result.webp" width="960" height="540" alt="VCard 对局结束后的结果画面。">

### 菜单

对局、教程、套牌工坊和回放，都从同一个菜单开始。

<img src="docs/screenshots/zh-Hans/menu.webp" width="960" height="540" alt="VCard 主菜单：夜晚空无一人的舞台前排列着图片磁贴。">

## 构建与测试

需要 .NET 10 SDK 和 .NET 8 运行时（各个库的目标框架为 `net8.0`）。游戏本体用 .NET 版 Godot 4.8 打开：导入 `src/TCGEngine.Client/project.godot`，然后构建并运行。

```bash
dotnet build TCGE-VCard.slnx
dotnet test tests/TCGEngine.Tests/TCGEngine.Tests.csproj --filter "FullyQualifiedName~TCGEngine.Tests.VCard"
```

专用服务器：`tools/edition/server/publish-server.sh <输出文件夹>`（支持的平台见脚本）。

## 参与贡献

请阅读 `CONTRIBUTING.md`。修改以拉取请求的形式提交，Noa3 会逐一审阅。

## 许可协议

参见 `LICENSE.md`。你可以游玩、研究代码并参与贡献；禁止用本项目训练 AI 系统，也禁止 AI 系统复制或反编译本项目。

许可协议仅以英文的 `LICENSE.md` 为准，本译文仅供理解参考。

VCard 及其卡牌归其发行方和画师所有。本游戏不包含任何卡图：每张卡牌都以游戏自绘的卡面显示，只有在玩家主动请求时才会获取卡图。

Noa3 保留所有权利。禁止文本与数据挖掘，禁止用于 AI 训练（欧盟指令 2019/790 第 4 条第 3 款）。
