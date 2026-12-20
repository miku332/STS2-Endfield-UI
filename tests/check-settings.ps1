#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/GodotSharp.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$type = $mod.GetType('SpireSelect.Settings.SettingsLayout', $true)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $view = [Activator]::CreateInstance($type, @([float]$size[0], [float]$size[1], $false))
    $run = [Activator]::CreateInstance($type, @([float]$size[0], [float]$size[1], $true))
    foreach ($n in 4..10) {
        if ($run.ArtTop($n) -gt 710 -or $run.Tab(0,$n).Size.Y -lt 52 -or
            $view.Tab(0,$n).Size.Y -ne [math]::Min(104,[math]::Floor(640/$n))) {throw "局内分页侵入返回区或局外分页改变 $size / $n"}
    }
    $page = $view.Page
    $areas = @($view.List, $view.Scrollbar, $view.Volume, $view.Reset, $view.Back)
    # 原生四页，加上模组注册的额外设置页。绘制与点击区域共用同一套坐标。
    foreach ($count in 4..10) {
        $previous = $null
        foreach ($i in 0..($count - 1)) {
            $tab = $view.Tab($i, $count)
            if ($tab.Position.Y -lt 170 -or $tab.Size.Y -lt 64 -or $tab.End.X -ge $view.List.Position.X -or
                $tab.End.Y -gt $view.ArtTop($count) -or ($previous -and $previous.Intersects($tab))) { throw "第 $i 个分页越界或重叠" }
            $previous = $tab
        }
        if ($view.ArtTop($count) -ge $page.BarTop) { throw '分页与底栏重叠' }
    }
    foreach ($i in 0..5) { $areas += $view.Tab($i, 6) }
    foreach ($a in $areas) {
        $box = $page.ButtonBounds($a, [Godot.Vector2]::Zero)
        if ($box.Position.X -lt 0 -or $box.Position.Y -lt 0 -or $box.End.X -gt $size[0] -or $box.End.Y -gt $size[1]) { throw "控件越界 $box" }
        foreach ($b in $areas) { if (!$a.Equals($b) -and $a.Intersects($b)) { throw "控件重叠 $a $b" } }
    }
    if ($view.List.Size.Y -lt 696 -or $view.List.End.Y -gt $page.BarTop) { throw '视频选项显示范围不足' }
    # 右侧可见区保持固定。覆盖截图中的约 400 像素偏移、快速拖到底、反向滚动和短列表。
    $viewport = $view.List.Size.Y
    foreach ($count in 5,9,20,37) {
        $height = 87 * $count - 18
        $bottom = $height -gt $viewport ? ($viewport - $height - 30) : 0
        foreach ($requested in 0,-228,-398.4,($bottom / 2),$bottom,-9000,-398.4,120,0) {
            $y = $type::ScrollY($requested, $height, $viewport)
            if ([Math]::Abs($y - [Math]::Clamp([double]$requested, [double]$bottom, 0.0)) -gt .01) { throw '设置列表滚动边界异常' }
            $origin = [Godot.Vector2]::new(0, $y)
            $visible = 0
            foreach ($i in 0..($count - 1)) {
                $line = [Godot.Rect2]::new(0, 87 * $i, 1152, 69)
                $row = $type::RowBounds($line, $origin)
                $expected = 87 * $i + $y
                if ([Math]::Abs($row.Position.Y - $expected) -gt .01 -or
                    $type::InView($row, $viewport) -ne ($expected -lt $viewport -and $expected + 69 -gt 0)) { throw '选项绘制与原生位置不一致' }
                if ($type::InView($row, $viewport)) { $visible++ }
            }
            if ($visible -eq 0) { throw "设置列表为空 $size $count $requested" }
            if ($requested -le $bottom -and ($row.End.Y -gt $viewport -or $row.Position.Y -lt 0)) { throw '末行未完整显示' }
        }
    }
    foreach ($height in 64,320,600) {
        foreach ($row in 0..3) {
            $free = $view.List.Size.Y - 87 * $row - 87
            $scale = $type::PopupScale($height, $free)
            if ($height * $scale -gt $free + 0.01 -or $scale -gt 1 -or $scale -lt .5) { throw '下拉选项越界或过小' }
        }
    }
}
if ($type::Fraction(-1,322) -ne 0 -or $type::Fraction(161,322) -ne .5 -or $type::Fraction(340,322) -ne 1) { throw '音量越界' }
if ($type::Thumb(700,1400) -ne .5 -or $type::Thumb(700,500) -ne 1) { throw '滚动条比例错误' }
# 静止时复用选单绘制结果，移动指针、改用手柄、切换焦点或更改值和尺寸时必须刷新。
$frame = $mod.GetType('SpireSelect.Settings.ChoiceFrame', $true)
$still = [Godot.Vector2]::new(120,80)
$popup = [Godot.Vector2]::new(394,600)
function New-ChoiceFrame($pointer, [bool]$directional, [uint64]$focus, [string]$value, $size) {
    [Activator]::CreateInstance($frame,@($size,$pointer,$directional,$focus,$value))
}
$initial = New-ChoiceFrame $still $false 0 '1920 × 1080' $popup
foreach ($i in 1..120) {
    if (!$initial.Equals((New-ChoiceFrame $still $false 0 '1920 × 1080' $popup))) { throw '静止选单重复刷新' }
}
$pad = New-ChoiceFrame $still $true 0 '1920 × 1080' $popup
if ($initial.Equals($pad) -or $pad.Equals((New-ChoiceFrame $still $true 5 '1920 × 1080' $popup)) -or
    $initial.Equals((New-ChoiceFrame $popup $false 0 '1920 × 1080' $popup)) -or
    $initial.Equals((New-ChoiceFrame $still $false 0 '2560 × 1440' $popup)) -or
    $initial.Equals((New-ChoiceFrame $still $false 0 '1920 × 1080' $still))) { throw '选单状态改变后未刷新' }
$game = [Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/sts2.dll")
$native = $game.GetType('MegaCrit.Sts2.Core.Nodes.CommonUi.NDropdownScrollbar', $true)
if ($native.GetField('hasControl').FieldType -ne [bool]) { throw '下拉滚动条拖动状态不可用' }
$paint = $mod.GetType('SpireSelect.OptionDrawing', $true)
$skin = $mod.GetType('SpireSelect.DarkScrollbar', $true)
if ($skin::Highlight($false,$false,$false) -or !$skin::Highlight($true,$false,$false) -or
    !$skin::Highlight($false,$true,$false) -or $skin::Highlight($true,$false,$true)) { throw '滚动条高亮状态不符' }
# 600 高的原版下拉框，Train 从 9 移至 503。先按本地坐标绘制，再由弹层统一缩放。
$bounds = [Godot.Rect2]::new(0,9,49.25,582)
foreach ($y in -30,9,100,256,390,503,600) {
    $ratio = $type::TrainRatio($y,88,600)
    $thumb = $paint::ScrollThumb($bounds,$ratio,(88/582))
    if ([Math]::Abs($thumb.Position.Y - [Math]::Clamp($y,9,503)) -gt .01 -or
        $thumb.Size.X -ne 9 -or $thumb.End.Y -gt 591.01) { throw "选单滑块脱离原版拖动位置 $y" }
}
if ($type::TrainRatio(12,88,106) -ne 0) { throw '无可用行程时滑块位置错误' }
Write-Host '设置页布局、列表双向滚动与末行、下拉框滑块跟随、悬停与拖动高亮、音量范围检查通过。'
