#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$nodes = 'MegaCrit.Sts2.Core.Nodes'
$screen = $game.GetType("$nodes.Screens.RelicCollection.NRelicCollection", $true)
$entry = $game.GetType("$nodes.Screens.RelicCollection.NRelicCollectionEntry", $true)
$scroll = $game.GetType("$nodes.GodotExtensions.NScrollableContainer", $true)
$view = $mod.GetType('SpireSelect.Modes.RelicCollectionView', $true)
$target = $scroll.GetField('_targetDragPosY', [Reflection.BindingFlags]'Instance,NonPublic')
if (!$screen.IsSubclassOf($game.GetType("$nodes.Screens.MainMenu.NSubmenu", $true)) -or
    !$view.GetConstructor([type[]]@($screen,[bool])) -or !$screen.GetProperty('Relics') -or
    !$entry.GetProperty('ModelVisibility') -or !$entry.GetField('relic') -or !$scroll.GetMethod('UpdatePadding') -or
    $target.FieldType -ne [float]) { throw '原版遗物收集接口不匹配' }
$mode = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
$collection = $mod.GetType('SpireSelect.Modes.CollectionLayout', $true)
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $menu = [Activator]::CreateInstance($mode, [object[]]@([float]$w,[float]$h,7))
    $layout = [Activator]::CreateInstance($collection, [object[]]@($menu))
    $page = $menu.Page
    $list = $layout.List
    if ($list.Intersects($layout.Detail) -or !$layout.Detail.Encloses($layout.Description) -or
        $layout.Description.Size.Y -lt 110 -or $layout.Detail.End.X -gt $page.Width -or
        $layout.Back.Position.Y -lt $list.End.Y -or $layout.Back.End.Y -gt $page.Height -or
        $layout.Columns -lt 12 -or ($w -eq 3440 -and $layout.Columns -le 12) -or
        $layout.Track.End.Y -gt $list.Size.Y -or $layout.Track.End.X -gt $list.Size.X) { throw "分栏或滚动条越界 $size" }
    # Enter, cross the gap, move to the sidebar or tabs, then scroll the old target away.
    $first = $layout.Tile(0,98,$true)
    $point = $list.Position + $first.GetCenter()
    $gap = $list.Position + [Godot.Vector2]::new(($first.End.X + 4),120)
    if (!$layout.HitsTile($point,0,$first) -or $layout.HitsTile($gap,0,$first) -or
        $layout.HitsTile($layout.Detail.GetCenter(),0,$first) -or $layout.HitsTile($layout.Tab(0,7).GetCenter(),0,$first) -or
        $layout.HitsTile($point,(-102 * $page.Scale),$first) -or
        !$layout.HitsTile($point,(-102 * $page.Scale),$layout.Tile($layout.Columns,98,$true)) -or
        $layout.HitsTile([Godot.Vector2]::new($point.X,120),(-140 * $page.Scale),$first)) {
        throw "移出、滚动或裁切后仍命中旧遗物 $size"
    }
    $right = 407
    foreach ($i in 0..6) {
        $tab = $layout.Tab($i,7)
        if ($tab.Position.X -le $right -or $tab.End.X -gt $page.Width -or $tab.End.Y -gt $list.Position.Y) {
            throw "分类标签越界 $size $i"
        }
        $right = $tab.End.X
    }
    if ($w -eq 1920 -and $h -eq 1080 -and (!$list.IsEqualApprox([Godot.Rect2]::new(0,127,1357,849)) -or
        $layout.Columns -ne 12 -or $layout.Left -ne 57.5 -or [Math]::Abs($right - 1862) -gt .01 -or
        $layout.GridHeight(31) -ne 296 -or $layout.GridHeight(42) -ne 398)) { throw '遗物网格偏离设计稿' }
    if ($layout.GridHeight(0) -ne 0 -or $layout.Jump(42,200,42) -ne 0 -or $layout.MaxScroll(200) -ne 0) {
        throw '空组或短列表不应产生滚动距离'
    }
    $y = 42
    foreach ($count in 12,31,42,1,16,100,7) {
        $top = $y
        $y += 56
        if ($w -eq 1920 -and $h -eq 1080 -and (($count -eq 12 -and $y -ne 98) -or ($count -eq 31 -and $y -ne 292) -or
            ($count -eq 42 -and $y -ne 690))) { throw '分组标题间距异常' }
        for ($i=0; $i -lt $count; $i++) {
            $box = $layout.Tile($i,$y,$count -eq 12)
            if ($box.Position.X -lt 0 -or $box.End.X -gt $layout.Track.Position.X -or
                $box.End.Y -gt $y + $layout.GridHeight($count) -or ($i -gt 0 -and $box.Intersects($prev)) -or
                ($count -eq 12 -and $i -eq 6 -and $box.Position.X - $prev.End.X -ne 34)) { throw "遗物格重叠或越界 $size $count $i" }
            $offset = [Godot.Vector2]::new(438,225)
            $hit = $page.ButtonBounds($box,$offset)
            if (!(($hit.GetCenter() + $offset).IsEqualApprox($box.GetCenter() * $page.Scale))) { throw "遗物点击区错位 $size $i" }
            $prev = $box
            $cases++
        }
        $y += $layout.GridHeight($count) + 46
    }
    $bottom = $layout.Jump($top,$y,42)
    if ($bottom -ne $layout.MaxScroll($y) -or $prev.End.Y - $bottom -gt $list.Size.Y -or
        $top -lt $bottom -or $layout.Jump(236,$y,42) -ne 194) { throw "跳转或最后一行被裁切 $size" }
    # The last group can be visible after the native container's entire measured rect has left the screen.
    # Exercise direct jumps, partial rows, fractional offsets and the final frame of overscroll recovery.
    $end = $layout.MaxScroll($y)
    foreach ($distance in -100,0,12.25,0,-70.5,0) {
        $position = [float](-($end + $distance) * $page.Scale)
        $window = $layout.ListWindow($position)
        $heading = [Godot.Rect2]::new($layout.Left,$top,$layout.Width,56)
        $subheading = [Godot.Rect2]::new($layout.Left,($top - 172),$layout.Width,54)
        if (!$window.Intersects($heading) -or !$window.Intersects($subheading) -or !$window.Intersects($prev) -or
            $window.Intersects($layout.Tile(0,98,$true))) { throw "滚动到底时分组或底板被裁掉 $size $distance" }
        foreach ($band in $heading,$subheading,$prev) {
            $paintY = ($band.Position.Y - $window.Position.Y) * $page.Scale
            $nativeY = $band.Position.Y * $page.Scale + $position
            if ([Math]::Abs($paintY - $nativeY) -gt .002) { throw "回弹时底板和图标错位 $size $distance" }
        }
    }
    $edge = $layout.ListWindow([float](-($top + 28) * $page.Scale))
    if (!$edge.Intersects($heading) -or $edge.Intersects($subheading)) { throw "半行分组标题裁切异常 $size" }
    foreach ($count in 1,7,$layout.Columns) {
        for ($i=0; $i -lt $count; $i++) {
            $links = $collection::Neighbors($i,$count,3,1)
            if ($links.Item1 -ne ($i + $count - 1) % $count -or $links.Item2 -ne ($i + 1) % $count -or
                $links.Item3 -ne [Math]::Min($i,2) -or $links.Item4 -ne 0) { throw "手柄焦点跨行异常 $count $i" }
        }
    }
}
Write-Output "遗物收集检查通过，覆盖原版接口、多种分辨率、7 个分类、$cases 个遗物位置、底部分组标题、回弹对齐与手柄导航。"
