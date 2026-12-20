#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$screen = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NPatchNotesScreen',$true)
$patch = $mod.GetType('SpireSelect.MainMenu.PatchNotesPatch',$true)
$layout = $mod.GetType('SpireSelect.MainMenu.PatchNotesLayout',$true)
$private = [Reflection.BindingFlags]'Instance,NonPublic'
$static = [Reflection.BindingFlags]'Static,NonPublic'
if (!$patch.GetMethod('Supported',$static).Invoke($null,@())) { throw '当前版本未找到更新日志接入点' }
foreach ($name in 'Loaded','Previous') {
    $hook = $patch.GetMethod($name,$static)
    $info = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($hook)
    $target = $screen.GetMethod($info.methodName,$private)
    $param = $hook.GetParameters()
    if ($info.declaringType -ne $screen -or !$target.GetMethodBody() -or $param[0].Name -cne '__instance' -or
        $param[0].ParameterType -ne $screen -or $param.Length -ne $target.GetParameters().Length+1) { throw "接入参数不符 $name" }
    if ($name -eq 'Loaded' -and (!$hook.IsDefined([HarmonyLib.HarmonyPostfix],$false) -or
        $param[1].Name -cne '__0' -or $param[1].ParameterType -ne [string])) { throw '读取日志参数不符' }
    if ($name -eq 'Previous' -and (!$hook.IsDefined([HarmonyLib.HarmonyPrefix],$false) -or
        $hook.ReturnType -ne [bool])) { throw '首页快捷键保护不符' }
}
$load = $screen.GetMethod('LoadPatchNoteText',$private)
$token = [Convert]::ToHexString([BitConverter]::GetBytes($load.MetadataToken))
foreach ($method in $screen.GetMethod('Open'),$screen.GetMethod('CreateNewPatchEntry',$private)) {
    if ([Convert]::ToHexString($method.GetMethodBody().GetILAsByteArray()) -notmatch "(28|6F)$token") { throw "日志创建路径变化 $method" }
}
$parse = $mod.GetType('SpireSelect.MainMenu.PatchNotesText',$true).GetMethod('Parse',$static)
foreach ($sample in @(@('[blue][b]改动：[/b][/blue]',2,'改动'),@('[b][blue]Cards:[/blue][/b]',2,'Cards'),
    @('[b]New: [green]A[/green][/b]',1,'New: A'),@('[b]Cards:[/b]',1,'Cards'),@('- [b]A[/b] B',0,'▪  [b]A[/b] B'),@('[i]text[/i]',0,'[i]text[/i]'))) {
    $result = $parse.Invoke($null,@($sample[0]))
    if ($result.Item1 -ne $sample[1] -or $result.Item2 -cne $sample[2]) {throw "正文格式错误 $result"}
}
$date = [datetime]::MinValue
if (!$layout::TryDate('res://localization/eng/patch_notes/2026_03_26.md',[ref]$date) -or $date.Day -ne 26 -or
    $date.Month -ne 3 -or $date.Year -ne 2026 -or $layout::TryDate('bad.md',[ref]$date)) { throw '日期解析不符' }
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $page = [Activator]::CreateInstance($layout,[object[]]@([float]$w,[float]$h))
    $bounds = [Godot.Rect2]::new(0,0,$w,$h)
    if ($page.Previous.Position.X -ne 1436 -or $page.Next.Position.X -ne 1648 -or
        $page.Next.Position.X - $page.Previous.End.X -ne 20 -or $page.Next.End.X -ne 1840 -or
        $page.Previous.Position.Y -ne $page.Next.Position.Y -or !$page.Reading.Encloses($page.Track) -or
        $page.Reading.End.Y -gt $page.Page.BarTop) { throw '翻页位置或滚动条边界错误' }
    foreach ($box in $page.Back,$page.Previous,$page.Next,$page.Reading) {
        $target = $page.Target($box)
        $rect = [Godot.Rect2]::new($target.Position,$target.Size*$page.Page.Scale)
        if (!$bounds.Encloses($rect) -or [math]::Abs($rect.Position.X - ($box.Position.X*$page.Page.Scale+($w-1920*$page.Page.Scale)/2)) -gt .01) { throw '点击范围偏移' }
    }
    foreach ($height in 0,250,848,849,3000,18000) {
        foreach ($requested in 100,0,-500,-50000) {
            $y = $page.ScrollY($requested,$height)
            if ($y -gt 0 -or $y -lt [math]::Min(0.0,$page.Reading.Size.Y-$height) - .001 -or
                ($requested -eq -50000 -and [math]::Abs($height+$y-[math]::Min([double]$height,$page.Reading.Size.Y)) -gt .001)) {throw '正文滚动边界错误'}
            $cases++
        }
    }
}
Write-Output "更新日志检查通过，覆盖首次打开与翻页路径、日期与正文格式、右下角双按钮定位和 $cases 组窗口及滚动边界。"
