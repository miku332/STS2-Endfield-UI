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
$screen = $game.GetType("$nodes.Screens.PotionLab.NPotionLab", $true)
$entry = $game.GetType("$nodes.Screens.PotionLab.NLabPotionHolder", $true)
$icon = $game.GetType("$nodes.Potions.NPotion", $true)
$state = $game.GetType('MegaCrit.Sts2.Core.Entities.UI.ModelVisibility', $true)
$model = $game.GetType('MegaCrit.Sts2.Core.Models.PotionModel', $true)
$view = $mod.GetType('SpireSelect.Modes.PotionLabView', $true)
if (!$screen.IsSubclassOf($game.GetType("$nodes.Screens.MainMenu.NSubmenu", $true)) -or
    !$view.GetConstructor([type[]]@($screen,[bool])) -or $icon.GetProperty('Model').PropertyType -ne $model -or
    $entry.GetField('_visibility',[Reflection.BindingFlags]'NonPublic,Instance').FieldType -ne $state -or
    !$model.GetProperty('LargeImage') -or !$model.GetProperty('DynamicDescription') -or !$icon.GetProperty('Image')) {
    throw '药水研究所原版接口不匹配'
}
$mode = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
$collection = $mod.GetType('SpireSelect.Modes.CollectionLayout', $true)
$lab = $mod.GetType('SpireSelect.Modes.PotionLabLayout', $true)
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $menu = [Activator]::CreateInstance($mode,[object[]]@([float]$w,[float]$h,67))
    $page = [Activator]::CreateInstance($collection,[object[]]@($menu))
    $right = 407
    foreach ($i in 0..3) {
        $tab = $page.Tab($i,4)
        if ($tab.Position.X -le $right -or $tab.End.X -gt $menu.Page.Width -or $tab.End.Y -ge $page.List.Position.Y) {
            throw "药水分类按钮越界 $size $i"
        }
        $right = $tab.End.X
    }
    foreach ($pair in @(@(15,6),@(4,0),@(0,0),@(0,5),@(1,1),@(31,9))) {
        $shared,$exclusive = $pair
        $grid = [Activator]::CreateInstance($lab,[object[]]@($page,$shared,$exclusive))
        $line = $grid.Divider($lab::Inset)
        if ($line.HasArea() -ne ($shared -gt 0 -and $exclusive -gt 0)) { throw '分隔线未跟随分组' }
        $boxes = @()
        for ($i = 0; $i -lt $shared + $exclusive; $i++) {
            $box = $grid.Tile($i,$lab::Inset)
            if ($box.Position.X -lt $page.Left -or $box.End.X -gt $page.Track.Position.X -or
                $box.End.Y -gt $lab::Inset + 50 + $grid.Height -or $box.Intersects($line) -or
                ($line.HasArea() -and (($i -lt $shared) -ne ($box.End.X -lt $line.Position.X)))) { throw "药水分栏越界 $size $pair $i" }
            foreach ($other in $boxes) { if ($box.Intersects($other)) { throw "药水图标重叠 $size $pair $i" } }
            $offset = [Godot.Vector2]::new(378,198)
            $hit = $menu.Page.ButtonBounds($box,$offset)
            if (!(($hit.GetCenter()+$offset).IsEqualApprox($box.GetCenter()*$menu.Page.Scale))) { throw '药水焦点偏移' }
            $boxes += $box
            $cases++
        }
        if ($shared -eq 15) {
            $main = $grid
            $mouse = $page.List.Position + $boxes[15].GetCenter()
            if (!$page.HitsTile($mouse,0,$boxes[15]) -or $page.HitsTile($mouse,0,$boxes[0]) -or
                $page.HitsTile(($page.List.Position + $line.GetCenter()),0,$boxes[15]) -or
                $page.HitsTile($page.Tab(1,4).GetCenter(),0,$boxes[15])) { throw "药水移出后高亮范围异常 $size" }
            if ($w -eq 1920 -and $h -eq 1080) {
                if (!$boxes[15].IsEqualApprox([Godot.Rect2]::new(963.5,84,96,89)) -or $grid.SectionHeight -ne 267 -or
                    $line.Position.X -ne 929.5) { throw '鲜血药水位置或分隔线偏离预览' }
                $centers = [float[]]@($boxes | Where-Object {$_.Position.Y -eq 183} | ForEach-Object {$_.GetCenter().X} | Sort-Object)
                if ($lab::Nearest($boxes[7].GetCenter().X,$centers) -ne 6 -or
                    $lab::Nearest($boxes[15].GetCenter().X,$centers) -ne 7) { throw '手柄跨行进入错误的药水分组' }
            }
        }
        if ($shared -eq 4) { $special = $grid }
    }
    $lastTop = $lab::Inset + 3 * $main.SectionHeight
    $height = $lastTop + $special.SectionHeight
    $previous = -1
    foreach ($i in 0..3) {
        $top = $lab::Inset + $i * $main.SectionHeight
        $jump = $lab::Jump($page,$top,$lastTop,$height)
        if ($jump -lt 0 -or $jump -gt $page.MaxScroll($height) -or ($jump -le $previous -and $page.MaxScroll($height) -gt 0) -or
            $top -lt $jump -or $top + 139 -gt $jump + $page.List.Size.Y) { throw "分类跳转异常 $size $i" }
        $previous = $jump
    }
    foreach ($delta in 0,13.5,0,-12,0) {
        $window = $page.ListWindow(-($previous + $delta) * $menu.Page.Scale)
        if (!$window.Encloses($special.Tile(3,$lastTop)) -or !$window.Intersects([Godot.Rect2]::new($page.Left,$lastTop,$page.Width,50))) {
            throw "特殊药水或标题在底部消失 $size"
        }
    }
}
Write-Output "药水研究所检查通过，覆盖原版接口、多种分辨率、4 个分类、$cases 个格子、手柄跨栏和底部回弹。"
