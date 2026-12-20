# 构建说明

使用构建脚本编译模组、运行[离线检查](../tests/)和生成安装包。所需界面资源位于[资源目录](../assets/)。

## 完整构建条件

- Windows、PowerShell 7.5 或更高版本，以及支持 `net9.0` 的 .NET SDK。
- 本机安装《杀戮尖塔 2》v0.115.0。将环境变量 `STS2_DIR` 指向游戏根目录。脚本从 `data_sts2_windows_x86_64` 引用 `sts2.dll`、`GodotSharp.dll` 和 `0Harmony.dll`。
- 保持 `assets/ui/` 和 `assets/fonts/` 中的资源及许可文件完整。

在仓库根目录运行以下命令即可编译并执行离线检查。

```powershell
./tools/build.ps1 -Sts2Dir $env:STS2_DIR -Check
```

构建输出位于 `build/`。追加 `-Package` 可生成安装包，校验通过后写入 `dist/`。
