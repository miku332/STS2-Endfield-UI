#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$layout = $mod.GetType('SpireSelect.Maps.MapLayout', $true)

# Harmony 会按名称提前调用 Prepare 等辅助方法，此时还没有地图实例。
# 仅解析已编译补丁的声明，不安装补丁，也不执行游戏方法。
$patch = $mod.GetType('SpireSelect.Maps.MapPatch', $true)
$hooks = @{}
foreach ($hook in $patch.GetMethods([Reflection.BindingFlags]'Public,NonPublic,Static,DeclaredOnly')) {
    if (!$hook.IsDefined([HarmonyLib.HarmonyPatch], $false)) { continue }
    if ($hook.Name -cin 'Prepare','Cleanup','TargetMethod','TargetMethods') {
        throw "地图补丁 $($hook.Name) 与 Harmony 辅助方法重名"
    }
    $target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($hook).methodName
    $hooks.Add($target, $hook)
}

# 仅查找接入点元数据，不创建游戏节点。
$screen = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapScreen', $true)
$signatures = @{
    Initialize = 'RunState'
    Open = 'Boolean'
    SetMap = 'ActMap,UInt64,Boolean'
}
if ($hooks.Count -ne $signatures.Count) { throw '地图只应接入初始化、打开和幕名更新，房间和路线由原版绘制' }
foreach ($name in $signatures.Keys) {
    $kind = if ($name -eq 'SetMap') { [HarmonyLib.HarmonyPrefix] } else { [HarmonyLib.HarmonyPostfix] }
    if (!$hooks.ContainsKey($name) -or !$hooks[$name].IsDefined($kind, $false)) {
        throw "地图补丁缺失或调用时机不匹配 $name"
    }
    $method = $screen.GetMethod($name,[Reflection.BindingFlags]'Public,NonPublic,Static,Instance,DeclaredOnly')
    if (!$method -or ($method.GetParameters().ParameterType.Name -join ',') -cne $signatures[$name] -or
        $method.IsStatic) { throw "地图接入点不匹配 $name" }
    $parameters = $hooks[$name].GetParameters()
    if ($parameters[0].Name -cne '__instance' -or $parameters[0].ParameterType -ne $screen -or
        ($name -eq 'Initialize' -and ($parameters.Count -ne 2 -or $parameters[1].Name -cne '__0' -or
        $parameters[1].ParameterType -ne $method.GetParameters()[0].ParameterType)) -or
        ($name -eq 'Open' -and ($parameters.Count -ne 2 -or $parameters[1].Name -cne '____runState' -or
        $parameters[1].ParameterType -ne $screen.GetField('_runState',[Reflection.BindingFlags]'NonPublic,Instance').FieldType)) -or
        ($name -eq 'SetMap' -and $parameters.Count -ne 1)) { throw "地图补丁参数不匹配 $name" }
}

# Godot 采用 expand 模式，窄屏增加逻辑高度，宽屏增加逻辑宽度。
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $zoom = [math]::Min($w / 1920,$h / 1080)
    $width = $w / $zoom
    $height = $h / $zoom
    $fit = $layout::Fit($width,$height)
    $left = .8 * $width + $fit.LegendInset
    if ($fit.Scale -ne 1 -or $fit.LegendY -lt 152 -or $fit.LegendY + 484 -ge $fit.Tools.Y -or
        [Math]::Abs($fit.Tools.X - $left) -gt .01 -or $left + 244 -gt $width -or
        $fit.Tools.Y + 68 -ge $fit.Share.Y -or $fit.Share.X + 172 -gt $width -or
        $fit.Share.Y + 64 -gt $height -or $left -lt $width / 2 + 684) {
        throw "图例或操作区超出边界或重叠 $size"
    }
    $box = [Godot.Vector2]::new($width,$height)
    foreach ($top in -1620,-1540) {
        $parchment = [Godot.Rect2]::new(0,$top,$width,3240)
        foreach ($y in -780,-600,-223.5,0,567.25,1800,1950) {
            $scroll = [Godot.Vector2]::new(0,$y)
            $paper = $layout::PaperBounds($scroll,$box,$false,$parchment)
            if (($paper.Position + $scroll) -ne [Godot.Vector2]::Zero -or $paper.Size -ne $box) {
                throw "滚动时白底未覆盖整个视口 $size $y"
            }
            if ($layout::PaperBounds($scroll,$box,$true,$parchment) -ne $parchment) {
                throw "分享时白底未对齐整张地图 $size $top"
            }
            $cases++
        }
    }
}
Write-Host "地图 3 个接入点、多种分辨率的操作区布局、$cases 组滚动和分享边界检查通过。"

# 地图、历史记录和极速路线共用原版楼层详情入口。只验证签名，不调用游戏。
$history = $mod.GetType('SpireSelect.Maps.MapHistoryLayout', $true)
$patch = $mod.GetType('SpireSelect.Maps.MapHistoryPatch', $true)
$target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($patch)
$set = $game.GetType('MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet', $true)
$native = $set.GetMethod('CreateAndShowMapPointHistory')
$hook = $patch.GetMethod('After',[Reflection.BindingFlags]'NonPublic,Static')
if ($target.declaringType -ne $set -or $target.methodName -cne $native.Name -or !$native.IsStatic -or
    $native.ReturnType -ne $set -or !$hook.IsDefined([HarmonyLib.HarmonyPostfix],$false) -or
    ($hook.GetParameters().Name -join ',') -cne '__0,__1,__result' -or
    ($hook.GetParameters().ParameterType.Name -join ',') -cne 'Control,NMapPointHistoryHoverTip,NHoverTipSet' -or
    ($native.GetParameters().ParameterType.Name -join ',') -cne 'Control,NMapPointHistoryHoverTip') {
    throw '地图历史详情接入点不匹配'
}
foreach ($sample in @(@('64/80生命    189金币','64','80','189'),@('0/90 HP    0 Gold','0','90','0'),
    @('28/72生命','28','72',''),@('31/65 HP','31','65',''),@('其他格式','','',''))) {
    $stats = $history::Stats($sample[0])
    if ($stats.Item1 -cne $sample[1] -or $stats.Item2 -cne $sample[2] -or $stats.Item3 -cne $sample[3]) {
        throw "楼层统计识别错误 $sample"
    }
}
if ($history::Room('精英: 多尼斯异鸟').Item2 -cne '多尼斯异鸟' -or $history::Room('宝箱房').Item2 -cne '宝箱房' -or
    $history::Room('Event: One: Two').Item2 -cne 'One: Two') { throw '房间标题截断' }
$actions = $history::Actions("`t[red]14点伤害[/red]`n`t[green]回复了6点生命[/green]`n`t5回合")
if (($actions -join '|') -cne '5回合|[red]14点伤害[/red]|[green]回复了6点生命[/green]' -or
    ($history::Actions("0 Damage`n1 Turn") -join '|') -cne '1 Turn|0 Damage' -or
    ($history::Actions("选择了休息`n回复了10点生命") -join '|') -cne '选择了休息|回复了10点生命') { throw '行动摘要顺序变化' }
$icon = '[img=top]res://images/packed/sprite_fonts/card_icon.png[/img]'
$rows = $history::Lines(((1..13 | ForEach-Object { "`t$icon$_" }) -join "`n"))
if ($rows.Count -ne 13 -or $rows[-1] -cne "${icon}13") { throw '长奖励列表或原版图标丢失' }

$positions = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $viewport = [Godot.Vector2]::new($w,$h)
    foreach ($x in 0,($w/2-48),($w-96)) {
        foreach ($y in 0,($h/2-48),($h-96)) {
            $node = [Godot.Rect2]::new($x,$y,96,96)
            foreach ($height in 140,443,1375) {
                $panel = [Godot.Vector2]::new(560,$height)
                foreach ($blitz in $false,$true) {
                    if ($blitz -and $y -ne 0) { continue }
                    $frame = $history::Place($node,$viewport,$panel,$blitz)
                    if ($frame.Position.X -lt 11.99 -or $frame.Position.Y -lt 11.99 -or $frame.End.X -gt ($w-11.99) -or
                        $frame.End.Y -gt ($h-11.99) -or !$frame.HasArea() -or $frame.Intersects($node) -or
                        ($blitz -and $frame.Position.Y -lt $node.End.Y) -or $frame.Size.X -gt $panel.X) {
                        throw "楼层历史详情越界或遮住节点 $size / $node / $frame"
                    }
                    $positions++
                }
            }
        }
    }
}
Write-Host "楼层历史详情接入、双语统计、战斗摘要、长奖励列表和 $positions 组提示框位置检查通过。"
