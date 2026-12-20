#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
if (!$Sts2Dir) { throw '请指定 -Sts2Dir。' }

# 只计算已编译模组中的矩形，不加载游戏逻辑或创建场景。
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/GodotSharp.dll")
$dll = "$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
$type = $mod.GetType('SpireSelect.Selection.SelectionSurface', $true)

foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w, $h = $size
    $zoom = [float][Math]::Min($w / 1920, $h / 1080)
    $surface = [Activator]::CreateInstance($type, [object[]]@([float]($w / $zoom), [float]($h / $zoom), $zoom))
    $bg, $left, $bar = $surface.Background, $surface.Info, $surface.Footer
    if ([Math]::Abs($left.End.X - 641) -gt 0.01 -or
        [Math]::Abs($left.End.Y - $bar.Position.Y) -gt 0.01 -or
        [Math]::Abs($surface.FooterTop - ($h / $zoom - 185)) -gt 0.01) {
        throw "内容边界偏移 $size"
    }
    # 弱震动幅度为 5，覆盖每档的上下极值即可覆盖其间所有帧。
    foreach ($factor in 0, 0.5, 1, 2, 4) {
        $shift = 5 * $factor
        if ($bg.Position.Y * $zoom + $shift -gt 0 -or $left.Position.Y * $zoom + $shift -gt 0 -or
            $bg.End.Y * $zoom - $shift -lt $h -or $bar.End.Y * $zoom - $shift -lt $h -or
            $bg.Position.X -gt 0 -or $bar.Position.X -gt 0 -or
            $bg.End.X * $zoom -lt $w -or $bar.End.X * $zoom -lt $w) {
            throw "震动时露出底层界面 $size × $factor"
        }
    }
    Write-Output "通过 $size"
}

# The mask must never cover the throne, the character, or a skin's own additional attachments.
$game = [Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/sts2.dll")
$portrait = $mod.GetType('SpireSelect.Selection.Portrait', $true)
$scenery = $portrait.GetField('RegentScenery', 'NonPublic,Static').GetValue($null)
$expected = @('swirls','spheric guardian','snecko','amogus','sentry','shapes','deca','cultist')
$expected += foreach ($letter in 97..104) { "stars_$([char]$letter)" }
$expected += foreach ($shape in 'guardian','snecko','amogus','sentry','shapes','deca','cultist') { "${shape}_outline" }
if (Compare-Object -ReferenceObject $expected -DifferenceObject $scenery -CaseSensitive) { throw '储君背景层范围异常' }
$sprite = $game.GetType('MegaCrit.Sts2.Core.Bindings.MegaSpine.MegaSprite',$true)
foreach ($method in 'ConnectBeforeWorldTransformsChange','DisconnectBeforeWorldTransformsChange') {
    if (!$sprite.GetMethod($method,[type[]]@([Godot.Callable]))) { throw "储君动画同步入口缺失 $method" }
}
Write-Output '储君背景层和动画同步接口检查通过。'
