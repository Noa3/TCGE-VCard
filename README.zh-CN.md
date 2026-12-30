[English](README.md) · [Deutsch](README.de.md) · [Español](README.es.md) · [日本語](README.ja.md) · **简体中文**

# TCGE VCard

<img src="docs/screenshots/zh-Hans/table.webp" width="960" height="540" alt="在 3D 演唱会舞台上进行的 VCard 对局，场上和手中都是 VTuber 卡牌。">

让你喜爱的 VTuber 登场！VTuber 集换式卡牌游戏 VCard 登陆 PC 和 Android：人机对战、好友对决、可玩的教程、卡组工坊以及动态全息卡牌。

**在浏览器中游玩:** https://noa3.github.io/TCGE-VCard/play/ – 无需安装，即可在此进行教程和对战机器人。在线对战、3D舞台和卡组工坊仅在应用中提供。

[![观看预告片](docs/screenshots/zh-Hans/presentation.webp)](https://noa3.github.io/TCGE-VCard/zh-Hans/#video)

**[观看预告片](https://noa3.github.io/TCGE-VCard/zh-Hans/#video)**

**全部 549 张卡牌均已实现，可正常使用.** 每张卡牌的效果和规则都由游戏处理，你只需专心取胜。

**下载：**[最新版本](https://github.com/Noa3/TCGE-VCard/releases/latest)提供 Windows, macOS, Linux, Android 安装包，每个都附有 SHA-256 校验和。

- **Windows** – 系统要求: Windows 10 或更高版本（64 位）；支持 Direct3D 12 或 Vulkan 1.0 的显卡. Windows 安装包没有数字签名。Windows SmartScreen 可能会提示“Windows 已保护你的电脑”：请点击“更多信息”，再点击“仍要运行”。
- **macOS** – 系统要求: Intel Mac 需 macOS 12 或更高版本，Apple 芯片 Mac 需 macOS 13 或更高版本；支持 Metal 3 的显卡. macOS 安装包未经过 Apple 公证，因此首次启动会被 macOS 拦下。之后请打开“系统设置”>“隐私与安全性”，选择“仍要打开”。在 macOS 14 及更早版本上，按住 Control 键点按应用并选择“打开”即可。
- **Linux** – 系统要求: 2019 年或之后发布的 Linux 发行版（64 位）；支持 Vulkan 1.0 的显卡. 解压压缩包，然后运行其中的程序。
- **Android** – 系统要求: Android 9 或更高版本；支持 Vulkan 1.0 的图形处理器. Android 会询问一次是否允许浏览器或文件管理器安装应用，请为本次安装授予权限。

项目主页：https://noa3.github.io/TCGE-VCard/zh-Hans/

## 截图

### 大幕拉开

全场暗下，聚光灯照亮舞台，你的VTuber如巨星般登场。

<img src="docs/screenshots/zh-Hans/entrance.webp" width="960" height="540" alt="黑暗舞台上聚光灯下的一张 VCard VTuber 卡牌，显示名字和 Power Level。">

### 决胜时刻

两位VTuber正面交锋，Power Level 更高者获胜，全场沸腾。

<img src="docs/screenshots/zh-Hans/combat.webp" width="960" height="540" alt="两张 VCard VTuber 卡牌相撞；胜者的 Power Level 闪耀，败者后退。">

### 让你的卡组闪耀

Rare、Ultra Rare、Secret Rare、Paradox 和 World：把特殊版本的卡牌放进卡组，欣赏动态全息效果。

<img src="docs/screenshots/zh-Hans/foils.webp" width="960" height="540" alt="五张带有全息效果的 VCard 卡牌，在舞台前展开成扇形。">

### 每个世界都会改变舞台

打出一张世界卡，整个会场都会随之变化：从沉没之城到黄金之门，42 个世界各有自己的景象。

<img src="docs/screenshots/zh-Hans/worlds.webp" width="960" height="540" alt="四场 VCard 对局，四个不同的世界舞台：熔岩、深海、祭典与霓虹都市。">

### 打出你的连招

Snap、Lock、Passive 和 Echo：串联卡牌效果，一步逆转战局。

<img src="docs/screenshots/zh-Hans/decision.webp" width="960" height="540" alt="VCard 对局中选中的一张卡牌，带有圆形符号和完整文字。">

### 549 张卡牌，组成你的卡组

在卡组工坊中搜索、筛选、搭配，或者直接用四副现成卡组开始游戏。

<img src="docs/screenshots/zh-Hans/workshop.webp" width="960" height="540" alt="显示卡牌目录的 VCard 套牌工坊。">

### 轻松上手

你处于劣势，只剩一个回合。教程就在牌桌上，教你如何逆转局势。

<img src="docs/screenshots/zh-Hans/lesson.webp" width="960" height="540" alt="VCard 第一节教程：提示在牌桌上讲解下一步怎么走。">

### 随时开始

对局、教程、卡组工坊和回放：选一个，开始玩。

<img src="docs/screenshots/zh-Hans/menu.webp" width="960" height="540" alt="VCard 主菜单：夜晚空无一人的舞台前排列着图片磁贴。">

## 构建与测试

需要 .NET 10 SDK 和 .NET 8 运行时（各个库的目标框架为 `net8.0`）。游戏本体用 .NET 版 [GodotN 4.9](https://github.com/Noa3/Godot-Noa) 打开：导入 `src/TCGEngine.Client/project.godot`，然后构建并运行。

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

VCard 及其卡牌归发行商和画师所有；本作是粉丝项目。下载包不含任何卡牌图片：经你同意后，游戏会从发行商处加载图片，在此之前每张卡牌都以游戏自绘的牌面显示。

Noa3 保留所有权利。禁止文本与数据挖掘，禁止用于 AI 训练（欧盟指令 2019/790 第 4 条第 3 款）。
