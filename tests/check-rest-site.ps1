#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$layout = $mod.GetType('SpireSelect.RestSites.RestLayout', $true)
$patch = $mod.GetType('SpireSelect.RestSites.RestPatch', $true)
$room = $game.GetType('MegaCrit.Sts2.Core.Nodes.Rooms.NRestSiteRoom', $true)
$target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($patch)
$postfix = $patch.GetMethod('Postfix', [Reflection.BindingFlags]'NonPublic,Static')
$ready = $room.GetMethod('_Ready')
if ($target.declaringType -ne $room -or $target.methodName -cne '_Ready' -or
    $ready.DeclaringType -ne $room -or $ready.GetParameters().Count -or $ready.IsStatic -or
    $postfix.ReturnType -ne [void] -or $postfix.GetParameters().Count -ne 1 -or
    $postfix.GetParameters()[0].Name -cne '__instance' -or $postfix.GetParameters()[0].ParameterType -ne $room) {
    throw '休息处接入方法不匹配'
}
$button = $game.GetType('MegaCrit.Sts2.Core.Nodes.RestSite.NRestSiteButton', $true)
$field = $patch.GetField('Executing', [Reflection.BindingFlags]'Static,NonPublic').GetValue($null)
if (!$field -or $field.DeclaringType -ne $button -or $field.Name -cne '_executingOption' -or
    $field.FieldType -ne [bool] -or $field.IsStatic) { throw '愈合执行状态不匹配' }
$manager = $game.GetType('MegaCrit.Sts2.Core.Nodes.Combat.NTargetManager', $true)
foreach ($signal in 'NodeHovered','NodeUnhovered','TargetingEnded') {
    $parameters = $manager.GetEvent($signal).EventHandlerType.GetMethod('Invoke').GetParameters()
    if ($signal -eq 'TargetingEnded') {
        if ($parameters.Count) { throw '取消目标信号不匹配' }
    } elseif ($parameters.Count -ne 1 -or $parameters[0].ParameterType -ne [Godot.Node]) { throw "选人信号不匹配 $signal" }
}
# 游戏使用 expand，先将像素分辨率换成游戏内坐标。
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $zoom = [math]::Min($w / 1920,$h / 1080)
    $view = [Godot.Vector2]::new($w / $zoom,$h / $zoom)
    foreach ($multi in $false,$true) {
        foreach ($count in 1..5) {
            $fit = $layout::Fit($view,$count,$multi)
            $left = ($view.X - $fit.RowWidth) / 2
            if ($left -lt $(if ($multi) { 272 } else { 48 }) -or $fit.Gap -lt 12 -or
                $fit.Top -lt $view.Y / 2 - 260 -or $fit.Top + $fit.Height -gt $view.Y / 2 - 80 -or
                $fit.Width -lt 260 -or $fit.RowWidth -ne ($count * $fit.Width + ($count-1) * $fit.Gap)) {
                throw "休息处选项越界 $w x $h / $count / $multi"
            }
            if ($count -le 3 -and ($fit.Width -ne 416 -or $fit.Height -ne 160 -or $fit.Gap -ne 26)) {
                throw '收窄版尺寸不符'
            }
            $cases++
        }
    }
    foreach ($x in 0,300,650,1250,($view.X-160)) {
        foreach ($top in 563,($view.Y - 280)) {
            $box = [Godot.Rect2]::new($x,$top,160,268)
            $preview = $layout::Preview($view,$box)
            if ($preview.Position.X -lt 12 -or $preview.End.X -gt $view.X - 12 -or $preview.Intersects($box) -or
                $preview.Position.Y -lt 12 -or $preview.End.Y -gt $view.Y - 12) { throw "治疗预览越界或遮挡角色 $size / $box" }
        }
    }
}
$standard = [Godot.Vector2]::new(1920,1080)
$duo = $layout::Fit($standard,3,$true)
if ($duo.Top -ne 291 -or $duo.RowWidth -ne 1300) { throw '多人选项未按预览定位' }
$rejected = $false
try { $null = $layout::Fit($standard,6,$true) } catch { $rejected = $_.Exception.GetBaseException() -is [InvalidOperationException] }
if (!$rejected) { throw '选项过多时应回退原版' }
$icon = $layout::Icon([Godot.Vector2]::new(256,169))
if ($icon.Size.X -ne 110 -or [math]::Abs($icon.Size.Y - 110 * 169 / 256) -gt .01 -or
    !$icon.GetCenter().IsEqualApprox([Godot.Vector2]::new(80,80))) { throw '原版图标变形或偏移' }
foreach ($case in @(@(32,70,21,53),@(65,70,21,70),@(80,80,24,80),@(8,73,21.9,29),@(20,80,39,59))) {
    $hp,$max,$amount,$expected = $case
    if ($layout::AfterHeal($hp,$max,$amount) -ne $expected) { throw "愈合预览错误 $case" }
}
Write-Output "休息处检查通过，覆盖接入方法、选人信号、$cases 组布局、图标、目标浮层和治疗上限。"
