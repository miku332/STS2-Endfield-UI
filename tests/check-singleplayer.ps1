#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
if (!$Sts2Dir) { throw '请指定 -Sts2Dir。' }

# 直接调用编译产物中的布局函数，不实例化游戏控件或读取存档。
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/GodotSharp.dll")
$dll = "$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
$type = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
$art = [Godot.Vector2]::new(380, 288)
$offset = [Godot.Vector2]::new(-27, 38)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w, $h = $size
    foreach ($count in 4, 5) {
        $layout = [Activator]::CreateInstance($type, [object[]]@([float]$w, [float]$h, $count))
        $page = $layout.Page
        $bg, $bar = $layout.Background, $layout.Footer
        foreach ($rect in $bg, $bar) {
            if ($rect.Position.X * $page.Scale -gt -20 -or $rect.End.X * $page.Scale -lt $w + 20 -or
                $rect.End.Y * $page.Scale -lt $h + 20) { throw "震动露边 $size / $rect" }
        }
        if ($bg.Position.Y * $page.Scale -gt -20 -or !$bar.Encloses($layout.Back)) { throw "背景或返回位置错误 $size" }
        $first = $layout.Card(0, 0)
        $last = $layout.Card($count - 1, 0)
        if ([Math]::Abs($first.Position.X + $last.End.X - $page.Width) -gt 0.01) { throw "卡片未居中 $size" }
        if ($w -eq 1920 -and $h -eq 1080 -and $count -eq 5 -and !$layout.Card(0, 1).IsEqualApprox([Godot.Rect2]::new(82,342,332,554))) {
            throw '首张卡片偏离设计稿'
        }
        foreach ($index in 0..($count - 1)) {
            foreach ($progress in 0, 0.25, 0.5, 0.8, 1) {
                $box = $layout.Card($index, $progress)
                $hit = $page.ButtonBounds($box, $offset)
                if (!(($hit.Position + $offset).IsEqualApprox($box.Position * $page.Scale)) -or
                    !$hit.Size.IsEqualApprox($box.Size * $page.Scale)) { throw "点击范围错位 $size / $index" }
                if ($box.Position.Y -lt $page.Top + 310 -or $box.End.Y -gt $page.BarTop -or
                    ($index -gt 0 -and $box.Intersects($layout.Card($index - 1, 1)))) { throw "卡片重叠 $size" }
                $image = $type::Artwork($box.Size.X, $progress, $art)
                $text = $type::Description($box, $image.End.Y, $progress)
                if ([Math]::Abs($image.Size.Aspect() - $art.Aspect()) -gt 0.001 -or $image.End.X -gt $box.Size.X -or
                    $text.Size.Y -lt 96 -or ($progress -gt 0.8 -and $text.End.Y -gt $box.Size.Y - 54)) {
                    throw "插画或说明区域异常 $size / $index / $progress"
                }
                $center = $box.GetCenter()
                $gap = $box.End + [Godot.Vector2]::new(10, -100)
                if (!$type::Highlighted($box, $center, $false, $false, $true) -or
                    $type::Highlighted($box, $gap, $false, $true, $true) -or
                    $type::Highlighted($box, $center, $true, $false, $true) -or
                    !$type::Highlighted($box, $gap, $true, $true, $true) -or
                    $type::Highlighted($box, $center, $false, $true, $false) -or
                    $type::Highlighted($box, $center, $true, $true, $false)) { throw "焦点与锁定状态错误 $size" }
            }
        }
    }
    Write-Output "通过 $size / 单人模式四项与五项布局、焦点、锁定和震动边界"
}
