# 安装与升级

从 [v1.0.0 Release](https://github.com/miku332/STS2-Endfield-UI/releases/tag/v1.0.0) 下载 `STS2-Endfield-UI-v1.0.0.zip`，按以下步骤安装。带 `source` 的压缩包和 GitHub 自动提供的 Source code 均为源码。

1. 完全退出游戏，打开游戏安装目录中的 `mods` 文件夹。
2. 如果装过测试版，先把清单中 ID 为 `SpireSelect` 的旧模组目录移到 `mods` 外备份。仅改文件夹名仍可能同时加载两个版本。
3. 把安装包里的 `Endfield-UI` 文件夹解压到 `mods`。检查目录层级，保留原文件名。
4. 启动游戏，确认模组列表中的 **STS2 Endfield UI** 已启用，按游戏提示重启。

```text
mods/
└── Endfield-UI/
    ├── Endfield-UI.dll
    ├── Endfield-UI.json
    ├── LICENSE.txt
    ├── THIRD-PARTY-NOTICES.md
    └── Saira-OFL.txt
```

游戏根据清单 ID 查找同名 DLL。如果模组列表有名称但界面没有变化，先检查文件名和目录层级。日志中的 `[Endfield-UI] Loaded` 表示模组已完成初始化。

在主菜单「退出」右侧切换主题。首次升级会读取旧版偏好，切换后单独保存新版设置。

要停用模组，在模组列表关闭它并重启游戏，或退出游戏后把整个 `Endfield-UI` 文件夹移出 `mods`。无需修改存档。

遇到未生效、局部原版显示或主题保存问题，请查看[兼容性与常见问题](compatibility.md)。

[版本说明](release-notes.md) · [返回项目首页](../README.md)
