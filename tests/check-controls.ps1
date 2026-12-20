#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
if (!$Sts2Dir) { throw '请指定 -Sts2Dir。' }

# 仅验证编译产物中的纯布局和状态逻辑，不创建游戏实例。
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/GodotSharp.dll")
$dll = "$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
$button = $mod.GetType('SpireSelect.ButtonState', $true)
foreach ($back in $true, $false) {
    foreach ($hint in $true, $false) {
        $area = $button::VisibleArea($back, $hint)
        $left = $back ? 40 : 0
        if ($area.Position.X -ne $left -or $area.End.X -ne ($left + 160) -or
            $area.Position.Y -lt 0 -or $area.End.Y -gt 110) { throw '侧边按钮越界' }
        if ($hint -and ($area.End.Y -gt 68 -or $area.GetCenter().X - 24 -lt $left -or
            $area.GetCenter().X + 24 -gt ($left + 160))) { throw '按键提示被遮挡' }
    }
}
if ($button::Held($false, $true, $false) -or $button::Held($true, $false, $false)) {
    throw '鼠标拖出按钮或松开后残留按下状态'
}
if (!$button::Held($true, $true, $false) -or !$button::Held($false, $false, $true)) {
    throw '鼠标或快捷键按下反馈缺失'
}
$state = [Activator]::CreateInstance($button)
$half = $state.Step($true, $true, $false, 0.07, $true)
if ([Math]::Abs($half.Sweep - 0.5) -gt 0.001) { throw '悬停擦入时长异常' }
if ($half.Step($true, $false, $false, 0.07, $true).Sweep -ne 0) { throw '移出后仍高亮' }
if ($state.Step($true, $true, $false, 0, $false).Sweep -ne 1) { throw '减少动效未生效' }
$down = $half.Step($true, $true, $true, 0, $true)
if (!$down.Pressed -or $down.Sweep -ne 1) { throw '按下反馈缺失' }
$locked = $down.Step($false, $true, $true, 0, $true)
if ($locked.Pressed -or $locked.Sweep -ne 0) { throw '禁用状态残留高亮' }
Write-Host '通用按钮的边缘裁切、按键提示和状态切换检查通过。'

$tip = $mod.GetType('SpireSelect.TipStyle', $true)
if ($tip::Background.ToHtml() -ne '121212ff') { throw '悬停提示应统一使用不透明黑底' }
if ($tip.GetMethod('OnLight')) { throw '不应再为浅色背景改写原版富文本' }
if ($mod.GetType('SpireSelect.TipSymbol')) { throw '仍包含自绘提示图标' }

foreach ($height in 720, 1080, 1440) {
    $wrap = $false
    $pair = $tip::StackHeight([float[]]@(142, 160), $height, [ref]$wrap)
    if ($wrap -or $pair -ne 312) { throw '主提示与关联提示高度异常' }
    $tall = $tip::StackHeight([float[]]@(160, 160, 160, 160, 160, 160, 160, 160, 160), $height, [ref]$wrap)
    if (!$wrap -or $tall -ge $height - 50 -or $tall -lt $height - 215) { throw '多列提示分栏异常' }
    $single = $tip::StackHeight([float[]]@($height), $height, [ref]$wrap)
    if ($single -lt $height) { throw '超高提示被压缩' }
}
Write-Host '悬停提示的统一底色、原生图标和分栏检查通过。'
