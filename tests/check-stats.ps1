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
$stats = "$nodes.Screens.StatsScreen"
$screen = $game.GetType("$stats.NStatsScreen", $true)
$row = $game.GetType("$stats.NCharacterStats", $true)
$entry = $game.GetType("$stats.NStatEntry", $true)
$view = $mod.GetType('SpireSelect.Modes.StatsView', $true)
$private = [Reflection.BindingFlags]'NonPublic,Instance'
if (!$view.GetConstructor([type[]]@($screen,[bool])) -or
    $row.GetField('_characterStats',$private).FieldType.FullName -ne 'MegaCrit.Sts2.Core.Saves.CharacterStats' -or
    !$entry.GetField('_hoverTip',$private) -or !$screen.GetMethod('OnSubmenuOpened') -or
    !$game.GetType("$stats.NGeneralStatsGrid",$true).GetMethod('LoadStats')) { throw '角色数据接入点不匹配' }

$mode = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
$layout = $mod.GetType('SpireSelect.Modes.StatsLayout', $true)
if ($layout::WinFraction(0,0) -ne 0 -or $layout::WinFraction(0,7) -ne 0 -or
    $layout::WinFraction(9,0) -ne 1 -or $layout::WinFraction(1,3) -ne 0.25) { throw '胜负比例错误' }

foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    foreach ($count in 0,1,5,6,9,32,100) {
        $menu = [Activator]::CreateInstance($mode,[object[]]@([float]$w,[float]$h,$count))
        $page = [Activator]::CreateInstance($layout,[object[]]@($menu))
        if ($page.Stage.End.X -ge $page.Details -or $page.Details + 849 -gt $menu.Page.Width -or
            [Math]::Abs($page.Stage.End.Y - $menu.Page.BarTop) -gt 0.01 -or
            $page.Toggle.Position.Y -lt $menu.Page.BarTop -or $page.Toggle.End.Y -gt $menu.Page.Height -or
            $page.Tab(0).End.X -ge $page.Tab(1).Position.X -or $page.Tab(1).End.X -ge $page.Strip.Position.X) {
            throw "角色数据分栏重叠 $size"
        }
        for ($i = 0; $i -lt 9; $i++) {
            $box = $page.Summary($i)
            if ($box.End.Y -ge $menu.Page.BarTop -or $box.End.X -gt $menu.Page.Width -or $box.Position.X -lt 0 -or
                ($i % 3 -gt 0 -and $page.Summary($i-1).End.X -ge $box.Position.X) -or
                ($i -ge 3 -and $page.Summary($i-3).End.Y -ge $box.Position.Y)) { throw "总体数据越界 $size $i" }
        }
        if ($page.Visible -ne [Math]::Min(5,$count) -or $page.Last -ne [Math]::Max(0,$count-5) -or
            $page.Scroll(0,-1) -ne 0 -or $page.Scroll(0,1000) -ne $page.Last) { throw "角色滚动边界错误 $count" }
        if (!$count) { continue }
        $left = $page.Strip.Position.X
        $right = $page.Strip.End.X
        if ($page.Last -gt 0) {
            $left = $page.Arrow($false).End.X
            $right = $page.Arrow($true).Position.X
            if ([Math]::Abs($page.Thumb($page.Last).End.X - $page.Rail.End.X) -gt 0.01 -or
                $page.Thumb(0).Position.X -ne $page.Rail.Position.X -or $page.Thumb(0).Size.X -le 0) {
                throw "滚动条未覆盖完整角色列表 $size $count"
            }
        }
        for ($i = 0; $i -lt $page.Visible; $i++) {
            $slot = $page.Slot($i)
            if ($slot.Position.X -le $left -or $slot.End.X -ge $right -or $slot.Size.X -lt 190) {
                throw "角色按钮重叠或过窄 $size $count $i"
            }
            $left = $slot.End.X
        }
        # 从任意一端用方向键定位角色，或从总体数据返回时重新显示所选角色。
        for ($i = 0; $i -lt $count; $i++) {
            foreach ($start in 0,$page.Last) {
                $offset = $page.Reveal($start,$i)
                if ($offset -lt 0 -or $offset -gt $page.Last -or $i -lt $offset -or $i -ge $offset + $page.Visible -or
                    $page.Reveal($offset,$i) -ne $offset) { throw "角色焦点未跟随 $size $count $i" }
            }
        }
    }
}
Write-Output '角色数据接入、胜负比例、多种分辨率、0 至 100 个角色的滚动和总体数据布局抽样检查通过。'
