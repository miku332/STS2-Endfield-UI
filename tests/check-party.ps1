#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$layout = $mod.GetType('SpireSelect.Modes.PartyLayout',$true)
$nodes = 'MegaCrit.Sts2.Core.Nodes'
$private = [Reflection.BindingFlags]'NonPublic,Instance'
foreach ($binding in @(
    @('Combat.PartySidebarPatch','NMultiplayerPlayerState','_Ready'),
    @('Modes.PartyDetailsPatch','NMultiplayerPlayerExpandedState','AfterCapstoneOpened')
)) {
    $patch = $mod.GetType("SpireSelect.$($binding[0])",$true)
    $target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($patch)
    $screen = $game.GetType("$nodes.Multiplayer.$($binding[1])",$true)
    $method = $screen.GetMethod($binding[2])
    $postfix = $patch.GetMethod('Postfix',[Reflection.BindingFlags]'NonPublic,Static')
    if ($target.declaringType -ne $screen -or $target.methodName -cne $binding[2] -or
        $method.DeclaringType -ne $screen -or $method.GetParameters().Count -or $method.IsStatic -or
        $postfix.GetParameters().Count -ne 1 -or $postfix.GetParameters()[0].Name -cne '__instance' -or
        $postfix.GetParameters()[0].ParameterType -ne $screen) { throw "局内队伍接入接口不匹配 $binding" }
}
if ($screen.GetField('_player',$private).FieldType -ne $game.GetType('MegaCrit.Sts2.Core.Entities.Players.Player',$true) -or
    $game.GetType("$nodes.CommonUi.NBackButton",$true).GetField('_showPos',$private).FieldType -ne [Godot.Vector2] -or
    $game.GetType("$nodes.CommonUi.NBackButton",$true).GetField('_moveTween',$private).FieldType -ne [Godot.Tween] -or
    $game.GetType("$nodes.Combat.NSelectionReticle",$true).GetProperty('IsSelected').PropertyType -ne [bool] -or
    !$screen.GetProperty('UseSharedBackstop') -or !$screen.GetMethod('AfterCapstoneClosed')) { throw '队员、返回、选中状态或遮罩接口不匹配' }

$sidebar = $mod.GetType('SpireSelect.Combat.PartySidebarPatch',$true)
if ($sidebar::Bounds.X -lt 68 + $sidebar::HealthWidth -or $sidebar::Bounds.Y -ge $sidebar::RowHeight -or
    157 + 3 * ($sidebar::RowHeight + 4) + $sidebar::Bounds.Y -gt 500) { throw '四人队伍侧栏越界或遮挡' }

foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $viewport = [Godot.Vector2]::new($size[0],$size[1])
    $scale = $layout::Scale($viewport)
    $origin = $layout::Origin($viewport)
    $center = $origin + $layout::Size * [float]($scale/2)
    if (!$center.IsEqualApprox($viewport / [float]2) -or $origin.X -le 0 -or $origin.Y -le 0) { throw "居中失败 $size" }
    $back = $layout::Back
    if ($back.Position.Y -lt 698 -or $back.End.Y -gt 790) { throw '返回按钮超出底栏' }
    foreach ($counts in @(@(0,0,0),@(4,2,9),@(10,0,11),@(11,3,12),@(27,5,28),@(30,10,9),@(31,11,10),@(37,5,28),@(108,26,140))) {
        $grids = $layout::Sections($counts[0],$counts[1],$counts[2])
        if ($grids[0].Last -ne [Math]::Max(0,[Math]::Ceiling($counts[0]/10)-3) -or
            $grids[1].Last -ne [Math]::Max(0,[Math]::Ceiling($counts[1]/10)-1) -or
            $grids[2].VisibleRows -lt 3 -or $grids[2].Window.End.Y -gt 666) { throw "列表容量错误 $counts" }
        if ($counts[0] -ge 21 -and ($grids[1].Window.Position.Y -ne 320 -or $grids[2].Window.Position.Y -ne 444)) { throw '遗物挤压下方区域' }
        $bottom = 0
        foreach ($grid in $grids) {
            if ($grid.Window.Position.Y -lt $bottom + 52 -or $grid.Window.End.X -gt 1512) { throw '分区重叠' }
            $bottom = $grid.Window.End.Y
            if ($grid.Start(-5,-1) -ne 0 -or $grid.Start(999,-1) -ne $grid.Last) { throw '滚动边界错误' }
            for ($row=0; $row -le $grid.Last; $row++) {
                if ($grid.Drag($grid.ThumbY($row)) -ne $row) { throw '拖动位置与显示内容不对应' }
            }
            for ($i=0; $i -lt $grid.Count; $i++) {
                foreach ($start in @(0,$grid.Last)) {
                    $first = $grid.Start($start,$i)
                    $box = $grid.Cell($i,$first)
                    if (!$box.HasArea() -or !$grid.Window.Encloses($box) -or $box.Intersects($grid.Track) -or
                        ($i -gt 0 -and $box.Intersects($grid.Cell(($i-1),$first)))) { throw "焦点目标越界或重叠 $counts $i" }
                    if ($grid.Columns -eq 10 -and ($box.Size.X -ne 48 -or $box.Size.Y -ne 48)) { throw '图标尺寸不符' }
                    $local = (($origin + $box.GetCenter() * $scale) - $origin) / $scale
                    if (!$box.HasPoint($local)) { throw "点击范围错位 $size $i" }
                }
            }
            if ($grid.Last -gt 0 -and ($grid.Cell(0,$grid.Last).HasArea() -or $grid.Cell(($grid.Count-1),0).HasArea())) { throw '屏外条目仍可命中' }
        }
    }
    Write-Host "通过 $size / 局内队员详情、空列表、遗物换行、滚动边界、拖动、焦点与点击坐标"
}
