#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
if (!$Sts2Dir) { throw '请指定 -Sts2Dir。' }

# 仅使用 Godot 的矩形类型和编译后的布局函数。无需游戏场景和玩家存档。
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/GodotSharp.dll")
$dll = "$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
$type = $mod.GetType('SpireSelect.MainMenu.MenuLayout', $true)

# RitsuLib 的滚动列表直接继承 Control，原版使用 VBoxContainer。
$listType = $mod.GetType('SpireSelect.MainMenu.MenuView', $true).GetField('list', 'NonPublic,Instance').FieldType
foreach ($container in [Godot.Control], [Godot.VBoxContainer]) {
    if (!$listType.IsAssignableFrom($container)) { throw "主菜单不接受 $container" }
}

foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w, $h = $size
    $layout = [Activator]::CreateInstance($type, [object[]]@([float]$w, [float]$h))
    $screen = [Godot.Rect2]::new(0, 0, $layout.Width, $layout.Height)
    $toolbar = @($layout.Tool(0), $layout.Tool(1), $layout.Tool(2), $layout.Tool(3))
    if ($toolbar[3].Position.X -ne $toolbar[2].End.X -or $toolbar[3].Position.Y -ne $toolbar[2].Position.Y -or
        $toolbar[3].Size.Y -ne $toolbar[2].Size.Y -or $toolbar[3].End.X -gt $layout.Version($false).Position.X) {
        throw "主题设置未紧邻退出按钮或侵入版本区域 $size"
    }
    $toolbar += @($layout.Version($true), $layout.ModStatus)
    foreach ($height in 32, 180, 540, 4000) {
        $popup = $layout.ModDetails($height)
        if (!$screen.Encloses($popup) -or $popup.End.Y -gt $layout.BarTop - 16 -or
            $popup.Intersects($layout.ModSettings) -or $popup.Intersects($layout.SaveInfo) -or
            $popup.End.X -ne $layout.ModStatus.End.X) { throw "模组列表与底栏或其他控件重叠 $size / $height" }
    }
    # 从多人模式经过间隙、空白区和底栏时，不能自动高亮单人模式。
    $solo = $layout.Row(0, 5)
    $multi = $layout.Row(1, 5)
    $gap = $solo.End + [Godot.Vector2]::new(-50, 2)
    foreach ($pointer in $multi.GetCenter(), $gap, $screen.GetCenter(), $toolbar[0].GetCenter(), $layout.ModStatus.GetCenter()) {
        if ($type::IsHighlighted($solo, $pointer, $false, $true)) { throw "鼠标高亮回弹 $size" }
    }
    if (!$type::IsHighlighted($multi, $multi.GetCenter(), $false, $false) -or
        $type::IsHighlighted($multi, $gap, $false, $false) -or
        $type::IsHighlighted($solo, $solo.GetCenter(), $true, $false) -or
        !$type::IsHighlighted($multi, $solo.GetCenter(), $true, $true)) { throw "焦点和输入方式不符 $size" }
    foreach ($hasRun in 0, 1) {
        foreach ($library in 0, 1) {
            foreach ($variant in 0..5) {
                $timeline = $variant % 2
                $extra = [Math]::Floor($variant / 2)
                # 继续、放弃替代单人模式。多人模式始终有位置。
                $count = 2 + $hasRun + $library + $timeline + $extra
                $areas = @($layout.Profile, $layout.ModSettings) + $toolbar
                if ($hasRun) { $areas += $layout.SaveInfo }
                for ($i = 0; $i -lt $count; $i++) {
                    $row = $layout.Row($i, $count)
                    if ($row.Position.Y -lt $layout.Top + 360 -or $row.End.Y -gt $layout.BarTop) {
                        throw "主菜单侵入标题或底栏 $size / $row"
                    }
                    if ($i -gt 0) {
                        $prev = $layout.Row(($i - 1), $count)
                        $spacing = $row.Position.Y - $prev.End.Y
                        if ($row.Size.Y -ne $prev.Size.Y -or [Math]::Abs($spacing - 4) -gt .001) {
                            throw "菜单行高或间距不一致 $size / $count 项 / 第 $i 行 / $prev → $row"
                        }
                        $between = [Godot.Vector2]::new($row.GetCenter().X, $prev.End.Y + $spacing / 2)
                        if ($prev.HasPoint($between) -or $row.HasPoint($between)) { throw '按钮间隙响应点击' }
                    }
                    $areas += $row
                }
                for ($i = 0; $i -lt $areas.Count; $i++) {
                    $box = $areas[$i]
                    foreach ($offset in [Godot.Vector2]::Zero, [Godot.Vector2]::new(642, 609)) {
                        $hit = $layout.ButtonBounds($box, $offset)
                        if (!(($hit.Position + $offset).IsEqualApprox($box.Position * $layout.Scale)) -or
                            !$hit.Size.IsEqualApprox($box.Size * $layout.Scale)) { throw "点击区域错位 $size / $box" }
                    }
                    if (!$screen.Encloses($box) -or $box.Size.Y * $layout.Scale -lt 40) {
                        throw "区域越界或过小 $size / $box"
                    }
                    for ($j = 0; $j -lt $i; $j++) {
                        if ($box.Intersects($areas[$j])) { throw "区域重叠 $size / $box / $($areas[$j])" }
                    }
                }
            }
        }
    }
    Write-Output "通过 $size / 24 种菜单组合"
}
