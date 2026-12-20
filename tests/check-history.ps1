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
$ns = "$nodes.Screens.RunHistoryScreen"
$screen = $game.GetType("$ns.NRunHistory", $true)
$view = $mod.GetType('SpireSelect.Modes.HistoryView', $true)
$private = [Reflection.BindingFlags]'NonPublic,Instance'
$run = $game.GetType('MegaCrit.Sts2.Core.Runs.RunHistory', $true)
$player = $game.GetType("$ns.NRunHistoryPlayerIcon", $true)
$card = $game.GetType("$ns.NDeckHistoryEntry", $true)
if (!$view.GetConstructor([type[]]@($screen,[bool])) -or
    $screen.GetField('_history',$private).FieldType -ne $run -or
    $screen.GetField('_index',$private).FieldType -ne [int] -or
    $screen.GetField('_runNames',$private).FieldType -ne [Collections.Generic.List[string]] -or
    $screen.GetField('_selectedPlayerIcon',$private).FieldType -ne $player -or
    $card.GetField('_amount',$private).FieldType -ne [int] -or !$card.GetProperty('FloorsAddedToDeck') -or
    !$game.GetType("$ns.NActHistoryEntry",$true).GetProperty('Entries') -or
    !$screen.GetMethod('SelectPlayer',$private) -or !$screen.GetMethod('RefreshAndSelectRun',$private)) {
    throw '历史记录的翻页、队友或楼层接口不匹配'
}
$dataType = $mod.GetType('SpireSelect.Modes.HistoryData', $true)
if (($dataType::PotionSlots(4,[int[]]@(0,1,3)) -join ',') -ne '0,1,3,2' -or
    ($dataType::PotionSlots(4,[int[]]@(3,1)) -join ',') -ne '3,1,0,2' -or
    ($dataType::PotionSlots(3,[int[]]@(0,0)) -join ',') -ne '0,1,2' -or
    ($dataType::PotionSlots(2,[int[]]@(-1,3)) -join ',') -ne '0,1') { throw '药水槽顺序错误' }
$layout = $mod.GetType('SpireSelect.Modes.HistoryLayout', $true)
$mode = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $menu = [Activator]::CreateInstance($mode,[object[]]@([float]$w,[float]$h,310))
    foreach ($counts in @(@(0,0,0),@(1,1,7),@(3,14,18),@(3,15,19),@(4,52,140))) {
        $acts,$relics,$cards = $counts
        $p = [Activator]::CreateInstance($layout,[object[]]@($menu,$acts,$relics,$cards))
        if ($p.Stage.End.X -ge $p.List.Position.X -or $p.List.End.X -ge $p.Track.Position.X -or
            $p.Track.End.X -gt $menu.Page.Width -or $p.List.End.Y -gt $menu.Page.BarTop + .01 -or
            $p.Arrow($false).End.X -ge $p.Arrow($true).Position.X -or $p.Arrow($true).End.X -gt $menu.Page.Width) {
            throw "历史记录分栏或翻页按钮越界 $size"
        }
        if ($acts -eq 3 -and $cards -eq 18 -and $p.MaxScroll -gt .01) { throw "预览布局无法一屏显示 $size" }
        foreach ($players in 1,2,4) {
            $end = 361
            for ($i = 0; $i -lt $players; $i++) {
                $b = $p.Player($i,$players)
                if ($b.Position.X -le $end -or $b.End.X + 525 -gt $p.Arrow($false).Position.X) { throw "多人头像重叠 $size" }
                $end = $b.End.X
            }
        }
        foreach ($j in 0,1) {
            if ($p.Inventory($j,0,9).Position.X -lt 205 -or $p.Inventory($j,8,9).End.Y -gt $menu.Page.BarTop) {
                throw "药水或徽章越界 $size"
            }
        }
        foreach ($count in 1,15,16,17,18,24) {
            $end = 93
            for ($i=0; $i -lt $count; $i++) {
                $box = $p.Point(0,$i,$count)
                if ($box.Position.X -le $end -or $box.End.X -gt $p.List.Size.X-116) { throw "路线重叠 $size $count" }
                $end = $box.End.X
            }
        }
        for ($i=0; $i -lt $relics; $i++) {
            $box = $p.Relic($i)
            if ($box.End.X -gt $p.List.Size.X+.01 -or $box.End.Y -gt $p.DeckTop-20 -or
                ($i -gt 0 -and $box.Intersects($p.Relic($i-1)))) { throw "遗物排版越界 $size $counts" }
        }
        for ($i=0; $i -lt $cards; $i++) {
            $box = $p.Card($i)
            if ($box.End.X -gt $p.List.Size.X+.01 -or $box.End.Y -gt $p.Height -or
                ($i -gt 0 -and $box.Intersects($p.Card($i-1)))) { throw "卡组排版越界 $size $counts" }
        }
        if ($cards -eq 140) {
            $last = $p.Card($cards-1)
            $hit = $p.HitBox($last,$p.MaxScroll)
            $first = $p.Card(0)
            if ($p.HitBox($first,$p.MaxScroll).HasArea() -or $p.HitBox($last,0).HasArea() -or
                [Math]::Abs($hit.Size.Y - $last.Size.Y) -gt .01 -or $hit.End.Y -gt $menu.Page.BarTop -or
                [Math]::Abs($p.HitBox($first,($first.Position.Y+17)).Size.Y - 60) -gt .01) {
                throw "滚动裁切或末行命中范围错误 $size"
            }
        }
    }
}
Write-Output '历史记录检查通过，覆盖原版接入接口、药水空槽、多种分辨率、多人按钮、分幕路线、多排遗物和长卡组滚动。'
