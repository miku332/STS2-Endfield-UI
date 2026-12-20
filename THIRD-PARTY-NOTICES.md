# 资源与第三方许可

## 项目代码与自制图形

本项目原创代码、脚本、测试、文档及自制界面图形采用 GPL-3.0-only（源码中的 `LICENSE`，安装包中的 `LICENSE.txt`）。图形授权仅涵盖项目作者依法享有的权利，不授予游戏原画、第三方素材、商标或其他人的权利。

| 文件 | 来源与许可 |
| --- | --- |
| `assets/ui/spire.png` | OpenAI 图像生成的尖塔线稿，保留生成来源元数据。作为本项目图形提供；AI 输出可能不具有排他性，版权保护依适用法律确定。 |
| `assets/ui/network-link.png` | 项目设计的断链图标，矢量源文件位于 `assets/ui/source/network-link.svg`。 |
| `assets/ui/combat-banners.png` | 项目设计的双剑与警戒图标，源文件位于 `assets/ui/source/battle-start.svg` 和 `enemy-turn.svg`。 |

图标贴图使用透明背景。战斗图标按双剑、警戒顺序横排，各占 92×92 的逻辑区域，四倍输出为 736×368。断链图标输出为 96×96。不同渲染器的抗锯齿可能不同，矢量文件保留图形路径，构建仍使用仓库中的 PNG。

## Saira 字体

Copyright 2020 The Saira Project Authors。

`assets/fonts/Saira.ttf` 为 Saira 非斜体可变字体，上游见 [Google Fonts](https://github.com/google/fonts/tree/de113c576b6e9ad48ff147030e50a91a1c41e5f5/ofl/saira)。字体采用 SIL Open Font License 1.1，完整版权及许可见 `Saira-OFL.txt`，分发字体时须一并保留。

## 运行时依赖

GodotSharp 与 Harmony 从用户安装的游戏中引用，工程不复制它们到安装包。上游 [Godot](https://godotengine.org/license/) 与 [Harmony 2.4.2.0](https://github.com/pardeike/Harmony/blob/v2.4.2.0/LICENSE) 使用 MIT 许可。未来若单独分发这些组件，应按实际分发版本保留其版权和许可。

`sts2.dll` 为游戏程序集。游戏本体、人物、卡牌插画、战斗场景及其他原版资源由游戏提供，不按本项目 GPL 再授权，也不随模组包分发。

## 游戏与品牌

《杀戮尖塔 2》及其相关素材归 Mega Crit 等相应权利人所有。《明日方舟：终末地》名称及相关标识归其相应权利人所有。本项目为非官方界面模组，不表示双方官方认可或合作。

GPL 对原创代码的授权不授予使用游戏内容或品牌的额外权利。Mega Crit 的 [内容政策](https://megacrit.com/content-policy/)允许制作符合条件的模组，并限制模组的收费和商业化方式。该政策与游戏相关权利应单独遵守，本项目不向 GPL 文本添加非商业限制。
