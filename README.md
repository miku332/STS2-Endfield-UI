<p align="center"><img src="docs/media/logo.png" width="90" alt="STS2 Endfield UI 标志"></p>

# STS2 Endfield UI

**杀戮尖塔 2 · 终末地风格界面重构**

![STS2 Endfield UI 宣传封面](docs/media/cover.png)

雾白与石墨灰双主题，黄色交互强调。重新设计菜单、战斗信息、地图外围和图鉴，保留游戏原有的角色、插画、战斗场景与操作规则。

[界面展示](#界面展示) · [完整功能](docs/features.md) · [版本说明](docs/release-notes.md) · [安装与升级](docs/installation.md) · [构建说明](tools/)

**[下载 v1.0.0 安装包](https://github.com/miku332/STS2-Endfield-UI/releases/download/v1.0.0/STS2-Endfield-UI-v1.0.0.zip)** · [版本说明](docs/release-notes.md)

GitHub 的 Download ZIP 提供源码。安装时请使用 Release 中的模组安装包。

## 主要功能

- **深浅主题**，主菜单一键切换，记住上次选择。
- **五种模式**，覆盖标准、每日挑战、自定、极速和恐惧的选人及多人准备页面。
- **局内界面**，统一战斗信息、卡框与牌堆、地图外围、商店、事件和奖励。
- **百科与记录**，重绘卡牌、遗物、药水和怪物图鉴，以及角色数据、历史记录和结算。

具体覆盖范围、保留原版的页面和适配限制见[功能清单](docs/features.md)。

## 界面展示

以下为游戏实机截图。截图中部分第三方角色、入口和提示来自同时启用的其他模组。

### 深浅主题

| 浅色主菜单 | 深色主菜单 |
| --- | --- |
| ![浅色主菜单](docs/media/main-menu-light.png) | ![深色主菜单](docs/media/main-menu-dark.png) |

<details open>
<summary>角色选择</summary>

原版人物与大字号角色信息，保留进阶、起始遗物和角色切换。

![铁甲战士角色选择](docs/media/character-select.png)

</details>

<details>
<summary>战斗界面</summary>

顶部信息栏、卡框、血条与回合操作，保留原版战斗场景。

![战斗界面](docs/media/combat.png)

</details>

<details>
<summary>地图</summary>

重绘外围信息与图例，地图底图、节点和路线沿用原版。

![地图界面](docs/media/map.png)

</details>

<details>
<summary>商店</summary>

卡牌、遗物、药水与移牌服务分区显示。

![商店界面](docs/media/shop.png)

</details>

<details>
<summary>百科大全</summary>

卡牌总览、遗物收集、药水研究所和怪物图鉴入口。

![百科大全](docs/media/compendium.png)

</details>

## 兼容与使用

| 项目 | 说明 |
| --- | --- |
| 目标游戏 | Windows 版《杀戮尖塔 2》v0.115.0 |
| 界面语言 | 简体中文、英文，其他语言沿用原版 |
| 模组标识 | `Endfield-UI` |
| 游戏规则 | 数值、存档和联机同步由原游戏处理 |

超出适配范围的第三方控件和页面优先沿用原版。多人、手柄、分辨率及常见问题见[兼容性说明](docs/compatibility.md)。

- [安装与升级](docs/installation.md)，包括从旧版迁移、切换主题及停用方法。
- [报告界面问题](https://github.com/miku332/STS2-Endfield-UI/issues/new?template=ui.yml)，请提供游戏及模组版本、分辨率、语言和复现步骤。

## 参与开发

使用 C#、.NET 9、Godot 4.5.1 Mono 和 Harmony。仓库包含界面源码、资源和配套脚本，编译需要本机游戏提供的程序集。

[工作区结构](docs/structure.md) · [界面模块](src/) · [构建与打包](tools/) · [离线检查](tests/)

## 许可证

Copyright © 2026 Mistline

本项目的原创模组代码、构建脚本、测试、文档及自制界面图形采用 [GNU 通用公共许可证第 3 版](LICENSE)（`GPL-3.0-only`）。GPL 允许对其覆盖的原创内容进行商业使用；这不替代游戏权利人的许可。分发时须遵守许可条款，包括保留相关声明，分发二进制版本时按第 6 条提供对应源码。

资源来源及游戏相关权利见[资源与第三方许可](THIRD-PARTY-NOTICES.md)。Saira 字体采用 SIL Open Font License 1.1，随安装包保留 `Saira-OFL.txt`。游戏本体、原画、商标及其他第三方资源不在本项目的授权范围内。

本项目与游戏官方无隶属关系。
