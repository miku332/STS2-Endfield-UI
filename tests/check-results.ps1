#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$paint = $mod.GetType('SpireSelect.Results.ResultPaint', $true)
$patch = $mod.GetType('SpireSelect.Results.ResultPatch', $true)
$screen = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen.NGameOverScreen', $true)
$target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($patch)
$hook = $patch.GetMethod('Ready', [Reflection.BindingFlags]'Static,NonPublic')
$ready = $screen.GetMethod('_Ready',[type[]]@())
if ($target.declaringType -ne $screen -or $target.methodName -cne '_Ready' -or
    $ready.DeclaringType -ne $screen -or !$ready.GetMethodBody() -or $ready.ReturnType -ne [void] -or
    !$hook.IsDefined([HarmonyLib.HarmonyPostfix],$false) -or $hook.ReturnType -ne [void] -or
    $hook.GetParameters().Count -ne 1 -or $hook.GetParameters()[0].Name -cne '__instance' -or
    $hook.GetParameters()[0].ParameterType -ne $screen) { throw '结算补丁与游戏方法不匹配' }

$history = $game.GetType('MegaCrit.Sts2.Core.Runs.RunHistory', $true)
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
if ($screen.GetField('_history',$flags).FieldType -ne $history -or
    $history.GetProperty('Win').PropertyType -ne [bool] -or
    $screen.GetField('_encounterQuote',$flags).FieldType -ne [string] -or
    $screen.GetField('_continueButton',$flags).FieldType.Name -cne 'NGameOverContinueButton' -or
    !$screen.GetMethod('OpenSummaryScreen',$flags)) { throw '结算数据或继续按钮接口已变更' }

$cases = @(
    '“[gold]敌人[/gold]”',
    'Defeat',
    "[green]1,234[/green]`n[green]23,456[/green]",
    "[green]1[/green]`n[green]2[/green]`n[green]123,456,789,012[/green]`n`n[blue]进阶 10[/blue]"
)
foreach ($text in $cases) {
    $styled = $paint::Message($text)
    if (($styled -replace '\[/?(?:b|color)(?:=#[0-9a-f]+)?\]','') -cne ($text -replace '\[/?(green|blue|gold)\]','') -or
        ([regex]::Matches($styled,'\[b\]')).Count -ne ([regex]::Matches($text,'\[green\]')).Count) {
        throw "结算富文本改变原有数据或换行 $text"
    }
}
$layout = $mod.GetType('SpireSelect.Results.SummaryLayout', $true)
$bar = $mod.GetType('SpireSelect.TopBar.BarLayout', $true)
$count = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $scale = [math]::Min($w / 1920,$h / 1080)
    $view = [Godot.Vector2]::new($w/$scale,$h/$scale)
    $body = $paint::Body($view)
    $button = $paint::ButtonSize
    $origin = $layout::Origin($view)
    $zoom = $layout::Zoom
    if ($origin.Y + ($layout::CaptionY - 15) * $zoom -lt $bar::Height + 20 -or
        [math]::Abs($origin.X + $layout::Width * $zoom / 2 - $view.X / 2) -gt 0.01 -or
        $origin.X -lt 0 -or $origin.Y + 841 * $zoom -ge $view.Y - 180) {
        throw "评分标题被顶部栏遮挡、双栏偏移或进度条侵入按钮区 $w x $h"
    }
    # 原生淡入会把按钮拉向旧坐标。模拟首次出现、重新启用及淡入中途的位置写入。
    $cached = [Godot.Vector2]::new($view.X/2 - 142, $view.Y - 171)
    $centered = [Godot.Vector2]::new(($view.X - $button.X)/2, $view.Y - 170)
    foreach ($start in ($cached + [Godot.Vector2]::new(16,0)), $centered) {
        foreach ($time in 0,0.25,0.5,0.99,1) {
            $current = $start.Lerp($cached, 1 - [math]::Pow(1 - $time,4))
            if (!$layout::MenuPosition($view,$button,$current,$true,$false).IsEqualApprox($centered) -or
                !$layout::MenuPosition($view,$button,$current,$false,$false).IsEqualApprox($current) -or
                !$layout::MenuPosition($view,$button,$current,$true,$true).IsEqualApprox($current)) {
                throw "评分页主菜单入场偏移或误改隐藏、排行榜按钮布局 $w x $h / $time"
            }
        }
    }
    foreach ($win in $true,$false) {
        $y = $paint::TitleY($view.Y,$win)
        if ($y - 132 * $paint::HeaderScale -lt $bar::Height + 20 -or $y + 86 * $paint::HeaderScale -ge $body.Position.Y -or
            [math]::Abs($body.GetCenter().X - $view.X/2) -gt 0.01 -or $body.Size.X -lt 850 -or
            $body.End.Y -ge $view.Y - 175 -or $button.X -ne 228 -or $button.Y -ne 82) {
            throw "结算标题、正文或按钮越界 $w x $h"
        }
        $count++
    }
}
Write-Output "胜负首屏检查通过，覆盖接入方法、结算数据字段、4 组富文本和 $count 组布局。"

$summaryPatch = $mod.GetType('SpireSelect.Results.SummaryPatch', $true)
$summaryPaint = $mod.GetType('SpireSelect.Results.SummaryPaint', $true)
$summaryTarget = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($summaryPatch)
$opened = $summaryPatch.GetMethod('Opened', [Reflection.BindingFlags]'NonPublic,Static')
$original = $screen.GetMethod('OpenSummaryScreen', $flags)
if ($summaryTarget.declaringType -ne $screen -or $summaryTarget.methodName -cne $original.Name -or
    !$original.GetMethodBody() -or $original.ReturnType -ne [void] -or
    !$opened.IsDefined([HarmonyLib.HarmonyPostfix],$false) -or $opened.ReturnType -ne [void] -or
    $opened.GetParameters().Count -ne 1 -or $opened.GetParameters()[0].ParameterType -ne $screen -or
    $opened.GetParameters()[0].Name -cne '__instance' -or $screen.GetField('_score',$flags).FieldType -ne [int]) {
    throw '评分页接入点或总分类型不匹配'
}
$badge = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen.NBadge',$true)
foreach ($name in '_title','_description') {
    if ($badge.GetField($name,$flags).FieldType.FullName -cne 'MegaCrit.Sts2.Core.Localization.LocString') {
        throw "徽章文字字段不匹配 $name"
    }
}
foreach ($text in '获得金币：1,240','Gold Gained: 1,240','恐惧') {
    $row = $layout::SplitLine($text)
    if ($row.Item1 -notin '获得金币','Gold Gained','恐惧' -or $row.Item2 -ne $(if ($text -eq '恐惧') {''} else {'1,240'})) {
        throw "评分明细拆分错误 $text"
    }
}
$spans = $summaryPaint::Description('A[blue]6[/blue]B[red]C[/red][gold]D[/gold]')
if (($spans.Text -join '') -cne 'A6BCD' -or $spans[1].Tint -eq $spans[3].Tint -or $spans[3].Tint -eq $spans[4].Tint) {
    throw '徽章颜色或文字错误'
}
foreach ($n in 1..5) {
    if ($layout::LineHeight($n)*$n -gt 280 -or $layout::LineHeight($n) -lt 48) { throw "评分条目越界 $n" }
}
$checked = 0
foreach ($kind in 'Badge','Discovery') {
    $limit = if ($kind -eq 'Badge') {24} else {5}
    $bounds = if ($kind -eq 'Badge') { [Godot.Rect2]::new(576,274,480,309) } else { [Godot.Rect2]::new(576,640,480,65) }
    foreach ($n in 1..$limit) {
        $boxes = @()
        for ($i=0; $i -lt $n; $i++) {
            $box = $layout::$kind($i,$n)
            if (!$bounds.Encloses($box)) { throw "$kind 越界 $n / $i" }
            foreach ($other in $boxes) {
                if ($box.Intersects($other)) { throw "$kind 点击范围重叠 $n / $i" }
            }
            $boxes += $box
            $checked++
        }
    }
}
Write-Output "评分与徽章检查通过，覆盖补丁与数据字段、双语计分、徽章文本和 $checked 个控件位置。"
