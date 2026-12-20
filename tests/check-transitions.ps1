#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$screen = $game.GetType('MegaCrit.Sts2.Core.Nodes.NTransition',$true)
$patch = $mod.GetType('SpireSelect.TransitionPatch',$true)
$motion = $mod.GetType('SpireSelect.TransitionMotion',$true)
$static = [Reflection.BindingFlags]'Static,NonPublic'
if (!$patch.GetMethod('Supported',$static).Invoke($null,@())) { throw '游戏过渡接口不兼容' }
foreach ($name in 'Startup','Close','Reveal','CloseRoom','RevealRoom') {
    $hook = $patch.GetMethod($name,$static)
    $info = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($hook)
    $type = if ($name -eq 'Startup') { $game.GetType('MegaCrit.Sts2.Core.Nodes.NGame',$true) } else { $screen }
    $target = $type.GetMethod($info.methodName,[Reflection.BindingFlags]'Instance,Public,NonPublic')
    $params = $hook.GetParameters()
    if (!$hook.IsDefined([HarmonyLib.HarmonyPostfix],$false) -or $info.declaringType -ne $type -or
        !$target.GetMethodBody() -or $hook.ReturnType -ne [void] -or $params[0].ParameterType -ne $type -or
        $params[0].Name -cne '__instance' -or $params[-1].Name -cne '__result' -or
        $params[-1].ParameterType -ne $target.ReturnType -or
        ($params.Length -eq 3 -and ($params[1].Name -cne '__0' -or $params[1].ParameterType -ne $target.GetParameters()[0].ParameterType))) {
        throw "过渡方法参数不符 $name"
    }
}
# 仅调用程序集里的纯计算，不启动游戏或创建引擎节点。
$coverage = $motion.GetMethod('Coverage',$static)
$edge = $motion.GetMethod('Edge',$static)
$caption = $motion.GetMethod('Caption',$static)
$count = 0
foreach ($room in $false,$true) {
    foreach ($opening in $false,$true) {
        foreach ($fast in $false,$true) {
            foreach ($duration in .8,2) {
                $last = if ($opening) { 1 } else { 0 }
                foreach ($i in 0..120) {
                    $time = $i / 120.0
                    $shader = if ($room) { 0 } elseif ($opening) { 1-$time*$time*$time } else { $time }
                    $simple = if ($opening) { 1-$time } elseif ($fast) { 1-(1-$time)*(1-$time) } else { $time }
                    $amount = $coverage.Invoke($null,@([float]$shader,[float]$simple,$room,$opening,$fast,[float]$duration))
                    if (![float]::IsFinite($amount) -or $amount -lt 0 -or $amount -gt 1 -or
                        ($opening -and $amount -gt $last) -or (!$opening -and $amount -lt $last) -or
                        ($i -eq 0 -and $amount -ne $last) -or ($i -eq 120 -and $amount -ne [int](!$opening))) {
                        throw "遮屏进度异常 $room $opening $fast $duration $i $amount"
                    }
                    $last = $amount
                    $count++
                }
            }
        }
    }
}
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $height = [float]($size[1] / [Math]::Min($size[0]/1920.0,$size[1]/1080.0))
    foreach ($opening in $true,$false) {
        $covered = $edge.Invoke($null,@($height,[float]1.0,$opening))
        $empty = $edge.Invoke($null,@($height,[float]0.0,$opening))
        if (($opening -and ($covered -lt $height+58 -or $empty -gt -58)) -or
            (!$opening -and ($empty -lt $height+58 -or $covered -gt -58))) { throw "过渡边缘露出 $size" }
    }
}
if ($coverage.Invoke($null,@([float]1.0,[float]0.0,$true,$false,$false,[float]0.8)) -ne 1 -or
    $coverage.Invoke($null,@([float]1.0,[float]1.0,$true,$true,$false,[float]0.0)) -ne 0 -or
    $caption.Invoke($null,@([float]0.18)) -ne 0 -or $caption.Invoke($null,@([float]0.32)) -ne 1) { throw '连续遮屏、跳过或短加载边界异常' }
Write-Output "5 个接入点、$count 个过渡采样、多种窗口边界检查通过"
