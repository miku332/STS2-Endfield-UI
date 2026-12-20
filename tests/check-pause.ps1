#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$ns = 'MegaCrit.Sts2.Core.Nodes.Screens'
$screen = $game.GetType("$ns.PauseMenu.NPauseMenu", $true)
$button = $game.GetType("$ns.PauseMenu.NPauseMenuButton", $true)
$stack = $game.GetType("$ns.MainMenu.NSubmenuStack", $true)
$view = $mod.GetType('SpireSelect.Modes.PauseView', $true)
if (!$view.GetConstructor([type[]]@($screen,[bool])) -or !$button.GetProperty('IsEnabled') -or
    !$screen.GetMethod('Initialize') -or !$screen.GetEvent('SubmenuClosed') -or
    !$stack.GetMethod('Push').GetParameters()[0].ParameterType.IsAssignableFrom($screen)) {
    throw '暂停菜单按钮、子菜单栈或关闭信号接口不匹配'
}
$layout = $mod.GetType('SpireSelect.Modes.PauseLayout', $true)
$mode = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    # 联机客户端、百科未解锁、标准单人、额外 SL 按钮、长列表、收起后的短列表。
    foreach ($hasExit in $true,$false) {
        $start = 0
        foreach ($count in 3,4,5,6,7,9,10,15,32,5) {
            $page = [Activator]::CreateInstance($mode,[object[]]@([float]$w,[float]$h,$count))
            $p = [Activator]::CreateInstance($layout,[object[]]@($page,$hasExit))
            $start = $p.Start($start,-1)
            $top = $p.Panel.Position.Y
            $bottom = $page.Page.Height - $p.Panel.End.Y
            if ([Math]::Abs($top - $bottom) -gt 1.01) { throw "暂停菜单未垂直居中 $size / $count，上方 $top，下方 $bottom" }
            if ($start -gt $p.Last -or $p.Panel.Position.Y -lt 43.9 -or $p.Panel.End.Y -gt $page.Page.Height-43.9 -or
                [Math]::Abs($p.Panel.GetCenter().X-$page.Page.Width/2) -gt .51 -or $p.Rows -ne $count-[int]$hasExit -or
                $p.Start(-1,-1) -ne 0 -or $p.Start(200,-1) -ne $p.Last) { throw "面板尺寸或滚动边界异常 $size / $count" }
            if ($hasExit -and $count -le 9 -and $p.Last -ne 0) { throw '四项 SL 扩展应能一屏显示' }
            if ($count -eq 32 -and $p.Last -eq 0) { throw '长列表缺少滚动' }
            if ($w -eq 1920 -and $h -eq 1080 -and $hasExit -and $count -eq 5 -and ($p.Panel.Position.X -ne 736 -or
                $p.Panel.Size.Y -ne 639)) { throw '标准面板与设计稿不匹配' }
            foreach ($focus in (0..($count-1) + ($count-1)..0)) {
                $start = $p.Start($start,$focus)
                if (!$p.Box($focus,$start).HasArea()) { throw "焦点离开可见区域 $focus" }
                $end = $p.Panel.Position.Y + 154
                $visible = 0
                for ($i=0; $i -lt $count; $i++) {
                    $box = $p.Box($i,$start)
                    if (!$box.HasArea()) { continue }
                    if ($box.Position.Y -lt $end-.01 -or $box.End.Y -gt $p.Panel.End.Y -or
                        $box.Position.X -lt $p.Panel.Position.X -or $box.End.X -gt $p.Track.Position.X) {
                        throw "按钮重叠或越界 $size / $count / $i / $start"
                    }
                    $end = $box.End.Y
                    $visible++
                }
                if ($visible -ne $p.Capacity+[int]$hasExit) { throw '可见按钮数量错误' }
                if ($hasExit -and $p.Box($p.Rows,$start).Position.Y -ne $p.Panel.End.Y-101) { throw '退出按钮位置改变' }
            }
            $start = $p.Last
        }
    }
    Write-Output "通过 $size 暂停菜单居中、SL 展开收起、长列表滚动与双向焦点检查"
}
