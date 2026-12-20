#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$ns = 'MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary'
$screen = $game.GetType("$ns.NCardLibrary", $true)
$grid = $game.GetType("$ns.NCardLibraryGrid", $true)
$order = $game.GetType("$ns.SortingOrders", $true)
$priority = $screen.GetField('_sortingPriority', [Reflection.BindingFlags]'NonPublic,Instance')
$view = $mod.GetType('SpireSelect.Modes.CardLibraryView', $true)
if (!$screen.IsSubclassOf($game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NSubmenu', $true)) -or
    !$view.GetConstructor([type[]]@($screen,[bool])) -or !$grid.GetProperty('VisibleCards') -or
    !$grid.GetProperty('YOffset').CanWrite -or $priority.FieldType -ne [Collections.Generic.List``1].MakeGenericType($order)) {
    throw '原版卡牌总览接口不匹配'
}
$mode = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
$library = $mod.GetType('SpireSelect.Modes.CardLibraryLayout', $true)
$keys = 'Rarity','Type','Cost','Alphabet'
for ($i=0; $i -lt 4; $i++) {
    foreach ($dir in 'Ascending','Descending') {
        $sort = $library::SortKey([Enum]::Parse($order, $keys[$i] + $dir))
        if ($sort.Item1 -ne $i -or $sort.Item2 -ne ($dir -eq 'Descending')) { throw "排序方向异常 $i $dir" }
    }
}
# 选中短线和悬停延长段共用一条底边，移入和移出都只改变长度。
foreach ($width in 55,70,149) {
    $box = [Godot.Rect2]::new(55,449,$width,49)
    foreach ($selected in $false,$true) {
        $start = if ($selected) { 24 } else { 0 }
        foreach ($sweep in 0,.25,.5,.75,1,.75,.5,.25,0) {
            $line = $library::Underline($box,$selected,$sweep)
            $length = $start + ($width - 10 - $start) * $sweep
            if (!$line.IsEqualApprox([Godot.Rect2]::new(55,494,$length,4))) {
                throw "底线粗细、位置或长度异常 $width / $selected / $sweep"
            }
        }
    }
}
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    foreach ($count in 4..9) {
        $menu = [Activator]::CreateInstance($mode, [object[]]@([float]$w,[float]$h,$count))
        $layout = [Activator]::CreateInstance($library, [object[]]@($menu))
        $page = $menu.Page
        $area = $layout.Grid
        # The native grid uses 300 x 422 cards at 80% and a 40-unit gutter.
        $columns = [Math]::Floor(($layout.ContentWidth + 40) / 280)
        $x = $area.Position.X + 56 + ($layout.ContentWidth - ($columns * 280 - 40)) / 2
        $y = $area.Position.Y + 80 + $library::GridOffset
        if ($columns -lt 5 -or $x + $columns * 280 - 40 -gt $layout.Track.Position.X -or
            !$area.Encloses($layout.Track) -or $y + 2 * 422 * .8 + 40 -gt $area.End.Y -or
            [Math]::Abs($area.End.Y - $page.BarTop) -gt .01) { throw "网格或滚动条越界 $size" }
        if ($w -eq 1920 -and $h -eq 1080 -and ($columns -ne 5 -or $x -ne 468 -or $y -ne 188 -or
            !$layout.Search.IsEqualApprox([Godot.Rect2]::new(1542,37,320,52)) -or
            !$layout.Option(0).IsEqualApprox([Godot.Rect2]::new(1340,996,202,64)))) { throw '卡牌总览偏离设计稿' }
        $boxes = @($layout.Back, $layout.Search)
        for ($i=0; $i -lt $count; $i++) { $boxes += $layout.Pool($i) }
        for ($i=0; $i -lt 13; $i++) { $boxes += $layout.Filter($i) }
        for ($i=0; $i -lt 4; $i++) { $boxes += $layout.Sort($i) }
        for ($i=0; $i -lt 3; $i++) { $boxes += $layout.Option($i) }
        for ($i=0; $i -lt $boxes.Count; $i++) {
            $box = $boxes[$i]
            if ($area.Intersects($box) -or $box.Position.X -lt 0 -or $box.End.X -gt $page.Width -or
                $box.Position.Y -lt 0 -or $box.End.Y -gt $page.Height) { throw "按钮越界 $size $count $i" }
            for ($j=0; $j -lt $i; $j++) {
                if ($box.Intersects($boxes[$j])) { throw "按钮重叠 $size $count $i $j" }
            }
            $offset = [Godot.Vector2]::new(16,320)
            $hit = $page.ButtonBounds($box,$offset)
            if (!(($hit.GetCenter()+$offset).IsEqualApprox($box.GetCenter()*$page.Scale))) { throw "点击区错位 $i" }
            $cases++
        }
    }
}
Write-Output "卡牌总览检查通过，覆盖选中与悬停底线、原版接口、8 个排序方向、多种分辨率、4 至 9 个卡池和 $cases 个按钮位置。"
