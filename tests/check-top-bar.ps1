#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/GodotSharp.dll")
$game = [Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$layout = $mod.GetType('SpireSelect.TopBar.BarLayout', $true)

# 使用逻辑像素，覆盖两个至八个药水槽、额外模式标记、计时器和原版存档提示占位。
$cases = 0
$widths = (& "$PSScriptRoot/window-sizes.ps1") | ForEach-Object { $_[0] }
foreach ($width in (($widths + @(1680,2580)) | Sort-Object -Unique)) {
    foreach ($slots in 2,3,5,8) {
        foreach ($extra in 0,100,360) {
            foreach ($timer in 0,164,212) {
                $left = 900 + 62 * $slots + $extra
                $right = 200 + 36 + 152 + 196 + 144 + $timer
                $fit = $layout::Fit($width, $left, $right)
                $gap = $fit.RightX - ($layout::Inset + $fit.LeftWidth * $fit.Scale)
                if ($fit.Scale -le 0 -or $fit.Scale -gt 1 -or $fit.LeftWidth -lt $left -or
                    $gap -lt 24 * $fit.Scale - 0.01 -or
                    [Math]::Abs($fit.RightX + $right * $fit.Scale + $layout::Inset - $width) -gt 0.01) {
                    throw "顶部栏越界或重叠，宽度 $width，药水槽 $slots，附加宽度 $extra，计时器 $timer"
                }
                if ($width -ge $left + $right + 56 -and $fit.Scale -ne 1) { throw '空间充足时不应缩小' }
                $cases++
            }
        }
    }
}
foreach ($case in @('0/80',0),@('64/80',.8),@('150/150',1),@('500/250',1),@('-1/45',0),@('0/0',-1),@('???',-1)) {
    if ([Math]::Abs($layout::HealthFraction($case[0]) - $case[1]) -gt .0001) { throw "生命显示异常 $case" }
}
# 只读取游戏类型，调用模组的纯配色函数，不创建 Godot 节点。
$bar = $game.GetType('MegaCrit.Sts2.Core.Nodes.CommonUi.NTopBar', $true)
$map = $game.GetType('MegaCrit.Sts2.Core.Nodes.CommonUi.NBlitzTopBarMap', $true)
$point = $game.GetType('MegaCrit.Sts2.Core.Nodes.CommonUi.NBlitzTopBarMapPoint', $true)
$route = $mod.GetType('SpireSelect.TopBar.BlitzRoute', $true)
if ($bar.GetProperty('BlitzMap').PropertyType -ne $map -or
    $route.GetMethod('Attach').GetParameters()[0].ParameterType -ne $map -or
    $map.GetProperty('MapPoints').PropertyType.GenericTypeArguments[0] -ne $point -or
    $point.GetField('_outline','Instance,NonPublic').FieldType -ne [Godot.TextureRect]) {
    throw '极速顶部路线、节点或描边接口不匹配'
}
$black = [Godot.Color]::new(0,0,0,0.5)
$edge = [Godot.Color]::new(0,0,0,0.2509804)
$line = $route::Tint($black, $false)
$outline = $route::Tint($edge, $true)
if (!$line.IsEqualApprox([Godot.Color]::new(1,1,1,0.74)) -or
    !$outline.IsEqualApprox([Godot.Color]::new(1,1,1,0.36)) -or $outline.A -ge $line.A) {
    throw '极速路线应呈半透明白色，描边应更淡'
}
foreach ($original in $line,$outline,[Godot.Color]::new(0,0,0,0),[Godot.Color]::new(0,0,0,0.8),[Godot.Color]::new(1,0,0,0.5)) {
    foreach ($isOutline in $false,$true) {
        if (!$route::Tint($original, $isOutline).IsEqualApprox($original)) { throw '不应覆盖已改色或隐藏的贴图' }
    }
}
Write-Host "顶部栏 $cases 组布局、生命显示、极速路线接口与配色检查通过。"
