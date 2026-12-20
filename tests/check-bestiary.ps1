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
$book = $game.GetType("$nodes.Screens.Bestiary.NBestiary", $true)
$entry = $game.GetType("$nodes.Screens.Bestiary.NBestiaryEntry", $true)
$scroll = $game.GetType("$nodes.GodotExtensions.NScrollableContainer", $true)
$view = $mod.GetType('SpireSelect.Modes.BestiaryView', $true)
$private = [Reflection.BindingFlags]'NonPublic,Instance'
if (!$view.GetConstructor([type[]]@($book,[bool])) -or $book.GetField('_selectedEntry',$private).FieldType -ne $entry -or
    $scroll.GetField('_targetDragPosY',$private).FieldType -ne [float] -or !$entry.GetProperty('IsDiscovered') -or
    !$book.GetProperty('Layout') -or !$game.GetType("$nodes.Screens.Bestiary.NBestiaryMoveButton", $true).GetProperty('Move')) {
    throw '怪物图鉴的选择、行动或滚动接口不匹配'
}
# 同帧重建时，旧角色筛选、怪物条目和行动仍在父节点中，直到帧末才释放。
$source = Get-Content -LiteralPath "$root/src/Modes/BestiaryView.cs" -Raw
foreach ($node in 'pool','list','moveList') {
    if ($source -notmatch "LiveChildren\($node\)") { throw "重入时未过滤待释放的图鉴控件 $node" }
}
if ($source -notmatch '!child\.IsQueuedForDeletion\(\)' -or $source -match 'actions.Length != moveList.GetChildCount') {
    throw '图鉴仍可能读取上一轮的控件'
}
# 缩略图按待机姿势边界居中。检查偏心、宽高差异、镜像和无效边界。
$portrait = $mod.GetType('SpireSelect.Modes.BestiaryPortrait', $true)
foreach ($sample in @(-130,-810,440,835,.33,.33),@(-370,-40,720,110,-.5,.5),@(40,-152,92,171,.4,.6)) {
    $bounds = [Godot.Rect2]::new($sample[0],$sample[1],$sample[2],$sample[3])
    $scale = [Godot.Vector2]::new($sample[4],$sample[5])
    $fit = $portrait::Fit($bounds, $scale)
    if (!$fit -or !($fit.Position + $bounds.GetCenter() * $fit.Scale).IsEqualApprox($portrait::TileSize / [float]2) -or
        [Math]::Abs($fit.Scale.X / $scale.X - $fit.Scale.Y / $scale.Y) -gt .001) { throw "怪物缩略图未等比居中 $sample" }
    $size = $bounds.Size * $fit.Scale.Abs()
    if ($size.X -gt 71.01 -or $size.Y -gt 66.01 -or ($size.X -lt 70.99 -and $size.Y -lt 65.99)) { throw "缩略图裁切或过小 $sample" }
}
if ($null -ne $portrait::Fit([Godot.Rect2]::new(0,0,0,1),[Godot.Vector2]::One) -or
    $null -ne $portrait::Fit([Godot.Rect2]::new(0,0,1,[float]::NaN),[Godot.Vector2]::One)) { throw '无效边界未回退到文字' }
$variants = @{ CubexConstruct='diamondeye,moss2'; TwoTailedRat='barnacles1,head1'; Toadpole='eye1,pattern1';
    ToughEgg='egg1'; KinFollower='hair_1'; PhantasmalGardener='short'; ScrollOfBiting='skin1'; Flyconid='' }
foreach ($name in $variants.Keys) {
    $monster = $game.GetType("MegaCrit.Sts2.Core.Models.Monsters.$name", $true)
    if (($portrait::Parts($monster) -join ',') -cne $variants[$name]) { throw "怪物缩略图缺少外观组件 $name" }
}
$mode = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
$layout = $mod.GetType('SpireSelect.Modes.BestiaryLayout', $true)
$collection = $mod.GetType('SpireSelect.Modes.CollectionLayout', $true)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $menu = [Activator]::CreateInstance($mode,[object[]]@([float]$w,[float]$h,97))
    $page = [Activator]::CreateInstance($layout,[object[]]@($menu))
    $tabs = [Activator]::CreateInstance($collection,[object[]]@($menu))
    if ($page.Stage.Position.X -ne $page.Sidebar.End.X -or $page.Stage.End.X -ge $page.Right -or
        $page.Stage.End.Y -gt $menu.Page.BarTop + 0.01 -or $page.Mode($false).End.X -ge $page.Mode($true).Position.X -or
        $page.Mode($true).End.X -gt $menu.Page.Width -or $page.Track.End.X -gt $page.Sidebar.Size.X) { throw "图鉴分栏重叠 $size" }
    foreach ($count in 1..5) {
        if ($tabs.Tab(0,$count).Position.X -lt 408 -or $tabs.Tab(($count-1),$count).End.X -gt $menu.Page.Width) { throw "章节越界 $size" }
    }
    foreach ($count in 1..12) {
        $bottom = $page.Mode($true).End.Y
        for ($i=0; $i -lt $count; $i++) {
            $box = $page.Move($i,$count)
            if ($box.Position.Y -le $bottom -or $box.End.Y -gt $menu.Page.BarTop -or $box.End.X -gt $menu.Page.Width -or
                $box.Size.Y -lt 36) { throw "行动按钮重叠或越界 $size $count" }
            $bottom = $box.End.Y
        }
    }
    foreach ($count in 1..14) {
        for ($i=0; $i -lt $count; $i++) {
            $box = $page.Filter($i,$count)
            if ($box.End.X -gt $menu.Page.Width -or $box.Position.Y -le $page.Mode($true).End.Y -or
                $box.End.Y + 345 -gt $menu.Page.BarTop) { throw "统计区越界 $size $count" }
        }
    }
    if ($page.Jump(37,5000) -ne 0 -or [Math]::Abs($page.Jump(4999,5000) - (5000 - $page.Sidebar.Size.Y)) -gt 0.001 -or
        $page.Jump(290,300) -ne 0) { throw "章节滚动超出范围 $size" }
    foreach ($pair in @(@(544,560),@(120,84),@(1220,702))) {
        $bounds = [Godot.Vector2]::new($pair[0],$pair[1])
        $zoom = $page.Zoom($bounds)
        if ($zoom -le 0 -or $bounds.X * $zoom -gt $page.Stage.Size.X -or $bounds.Y * $zoom -gt $page.Stage.Size.Y) {
            throw "怪物展示区域越界 $size"
        }
    }
}
Write-Output '怪物图鉴接口、缩略图外观与等比居中、多种分辨率、章节滚动、怪物缩放、行动与统计布局检查通过'
