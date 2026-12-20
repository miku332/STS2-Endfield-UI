# 离线检查

在仓库根目录运行以下命令，编译后执行全部检查。

```powershell
./tools/build.ps1 -Sts2Dir $env:STS2_DIR -Check
```

检查覆盖游戏接口、界面布局、焦点与点击区域、主题偏好、资源和许可文件。环境要求见[构建说明](../tools/)。

编译后也可以单独检查一个模块。

```powershell
./tests/check-settings.ps1 -Sts2Dir $env:STS2_DIR
```

离线检查不启动游戏。动画、手柄和多人交互需要在游戏中验证。
