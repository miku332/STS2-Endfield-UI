#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$prefix = 'MegaCrit.Sts2.Core.Nodes.Screens.ModdingScreen'
$screen = $game.GetType("$prefix.NModdingScreen", $true)
$row = $game.GetType("$prefix.NModMenuRow", $true)
$patch = $mod.GetType('SpireSelect.Settings.ModdingPatch',$true)
$layout = $mod.GetType('SpireSelect.Settings.ModdingLayout',$true)
$static = [Reflection.BindingFlags]'Static,NonPublic'
foreach ($name in 'Open','Select') {
    $hook = $patch.GetMethod($name,$static)
    $info = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($hook)
    $method = $screen.GetMethod($info.methodName)
    $argsInfo = $hook.GetParameters()
    if ($info.declaringType -ne $screen -or !$hook.IsDefined([HarmonyLib.HarmonyPostfix],$false) -or
        $argsInfo[0].Name -cne '__instance' -or $argsInfo[0].ParameterType -ne $screen -or !$method.GetMethodBody() -or
        $method.GetParameters().Count+1 -ne $argsInfo.Count) { throw "模组设置接入点已变化 $name" }
    if ($name -eq 'Select' -and ($argsInfo[1].Name -cne '__0' -or $argsInfo[1].ParameterType -ne $row -or
        $method.GetParameters()[0].ParameterType -ne $row)) { throw '模组选择参数不符' }
}
$plain = $mod.GetType('SpireSelect.Settings.ModDetails',$true).GetMethod('PlainError',$static)
if ($plain.Invoke($null,@('模组[red]A[/red]需要[blue]B[/blue]')) -cne '模组A需要B') { throw '错误文本处理不符' }
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $page = [Activator]::CreateInstance($layout,[object[]]@([float]$w,[float]$h))
    $bounds = [Godot.Rect2]::new(-$page.Left,0,$page.Page.Width,$page.Page.Height)
    $boxes = @($page.List,$page.Track,$page.Details,$page.Back,$page.Create,$page.Get)
    for ($i=0; $i -lt $boxes.Count; $i++) {
        if (!$bounds.Encloses($boxes[$i])) {throw "控件超出窗口 $w x $h"}
        for ($j=0; $j -lt $i; $j++) {
            if ($boxes[$i].Intersects($boxes[$j])) {throw "控件重叠 $w x $h"}
        }
    }
    if (!$page.ShowArt(300) -or $page.ShowArt($page.Details.Size.Y) -or $page.List.End.Y -ge $page.Page.BarTop -or
        $page.Back.Position.Y -lt $page.Page.BarTop) {throw '底图或底栏越界'}
    foreach ($count in 0,1,9,10,13,100) {
        $height = [math]::Max(0,76*$count-4)
        $min = [math]::Min(0.0,$page.List.Size.Y-$height)
        foreach ($request in 100,0,-250,-50000) {
            $y = $page.ScrollY($request,$height)
            if ($y -gt 0 -or $y -lt $min - .001 -or ($request -eq -50000 -and [math]::Abs($y - $min) -gt .001) -or
                ($height -gt 0 -and $height+$y -le 0)) {throw "模组列表越界 $w x $h / $count / $request"}
            $cases++
        }
    }
}
Write-Output "模组管理检查通过，覆盖两个原版接入点、错误文本和 $cases 组窗口及滚动边界。"
