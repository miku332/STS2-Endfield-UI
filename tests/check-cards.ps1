#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$header = $mod.GetType('SpireSelect.Cards.CardHeader', $true)
$text = $mod.GetType('SpireSelect.Cards.CardText', $true)

# 只读程序集元数据，不调用原版方法或创建游戏对象。
foreach ($target in @('NCard','UpdateVisuals',2), @('NCard','OnFreedToPool',0), @('NCard','Reload',0),
    @('NCard','SetPretendCardCanBePlayed',1),
    @('Holders.NCardHolder','OnFocus',0), @('Holders.NCardHolder','OnUnfocus',0), @('Holders.NPreviewCardHolder','OnFocus',0)) {
    $type = $game.GetType("MegaCrit.Sts2.Core.Nodes.Cards.$($target[0])",$true)
    $method = $type.GetMethod($target[1],[Reflection.BindingFlags]'Instance,Public,NonPublic,DeclaredOnly')
    if (!$method -or $method.GetParameters().Length -ne $target[2] -or $method.IsAbstract) {
        throw "卡牌接入方法不匹配 $target"
    }
}
$cases = 0
foreach ($energy in $true,$false) {
    foreach ($hand in $true,$false) {
        foreach ($focus in $true,$false) {
            foreach ($width in 0,38,54,74,130) {
                $layout = $header::Layout($energy,$hand,$focus,$width)
                $show = !$hand -or $focus
                if (($layout.TypeWidth -gt 0) -ne $show -or $layout.TitleWidth -lt 110 -or
                    ($energy -and $layout.TitleLeft -lt -70) -or $layout.TitleLeft -lt -130 -or
                    $layout.TitleLeft + $layout.TitleWidth + $layout.TypeWidth + 16 * [int]$show -gt 130) {
                    throw "费用、名称或类型重叠 $energy $hand $focus $width"
                }
                $cases++
            }
        }
    }
}
$examples = @(
    @('[center]造成10点伤害。[/center]','造成[b]10[/b]点伤害。'),
    @('[green]3[/green]层[gold]易伤[/gold]','[color=#087038][b]3[/b][/color]层[u]易伤[/u]'),
    @('[red]0[/red]','[color=#af2926][b]0[/b][/color]'),
    @('[purple]Deal 12 damage.[/purple]','[color=#71349b]Deal [b]12[/b] damage.[/color]'),
    @('[center]X[img]res://test2/star3.png[/img][/center]','X[img]res://test2/star3.png[/img]'),
    @('[img=32x32]res://test/5.png[/img]2','[img=32x32]res://test/5.png[/img][b]2[/b]'),
    @('[font_size=19][gold][green]3[/green][/gold][/font_size]','[font_size=19][u][color=#087038][b]3[/b][/color][/u][/font_size]'),
    @("[center]A`nB[/center]","A`nB"), @('[sine]X[/sine]','[sine]X[/sine]'), @('','')
)
foreach ($sample in $examples) {
    if ($text::OnPaper($sample[0]) -cne $sample[1]) { throw "卡牌描述转换异常 $sample" }
}
Write-Host "卡牌 7 个接入方法、$cases 组标题布局和 $($examples.Count) 组富文本检查通过。"

# 原版手牌以屏幕底边为原点。五至十张牌时最外侧的中心点在屏幕外，
# 卡框顶边、费用、标题和手牌序号仍须在屏幕内，并保持正确的前后顺序。
$geometry = $mod.GetType('SpireSelect.Cards.CardGeometry', $true)
if (!$geometry::Ordered(1,2,3) -or $geometry::Ordered(2,1,3) -or $geometry::Ordered(1,3,2)) {
    throw '卡框应在高亮上方、插画下方'
}
$frame = $geometry::Frame
$badge = $geometry::Badge
$star = $geometry::StarCenter($true)
$border = $geometry::StarBorder
if ($star.X -ne $geometry::EnergyCenter.X -or $star.Y + $border[0].Y -lt $badge[2].Y -or
    $geometry::StarCenter($false) -ne $geometry::EnergyCenter) {
    throw '双费用应上下对齐且不重叠，只有星星时应使用标题栏费用位'
}
foreach ($point in ($border + $geometry::StarBadge)) {
    if ($star.X + $point.X -lt -142 -or $star.X + $point.X -gt -78 -or
        $star.Y + $point.Y -lt -148 -or $star.Y + $point.Y -gt -90) {
        throw "星星费用超出卡内左上角预留范围 $point"
    }
}
foreach ($energy in $true,$false) {
    foreach ($hasStar in $true,$false) {
        $top = if ($hasStar) { -116 } else { -161 }
        $shift = $geometry::EnchantmentShift($energy,$hasStar,$top)
        if ($energy -and $hasStar) {
            if ($top + $shift -lt $star.Y + $border[2].Y + 4 -or
                $geometry::EnchantmentShift($energy,$hasStar,($top + $shift)) -ne 0) {
                throw '附魔应避开星星费用，重复刷新不能继续下移'
            }
        } elseif ($shift -ne 0) { throw '单费用或无费用牌不应移动附魔' }
    }
}
$index = $geometry::Index
if ($frame.Count -ne 5 -or $badge.Count -ne 4 -or $index.End.Y -ge $frame[0].Y) {
    throw '卡框或费用底色缺失，或手牌序号与牌面重叠'
}
$outer = @(@(10,8,.8), @(13,9,.8), @(18,9,.8), @(28,12,.76), @(37,12,.72), @(38,15,.68))
foreach ($slot in $outer) {
    $offset,$angle,$scale = $slot
    foreach ($side in -1,1) {
        $radians = $side * $angle * [Math]::PI / 180
        $headerBottom = $geometry::TitleY + 27
        $points = @($frame[0], $frame[1], $index.Position, $index.End,
            ($star + [Godot.Vector2]::new(-16,17)), ($star + [Godot.Vector2]::new(16,17)),
            [Godot.Vector2]::new(-130,$headerBottom), [Godot.Vector2]::new(130,$headerBottom)) + $badge
        foreach ($point in $points) {
            $y = $offset + $scale * ($point.X * [Math]::Sin($radians) + $point.Y * [Math]::Cos($radians))
            if ($y -ge 0) { throw "边缘手牌内容越过屏幕底部 $slot $side $point" }
        }
    }
}
Write-Host '卡牌层级、星星费用、4 组附魔位置和 12 组边缘手牌布局检查通过。'

# 回收时控件可能已经离开场景树，不能将计算出的位置当作图标中心的偏移量写回。
$view = Get-Content -LiteralPath "$root/src/Cards/CardView.cs" -Raw
if ($view -match 'Geometry\((starCost|cost)\)|(starCost|cost)\.(Position|Size)\s*=') {
    throw '费用数字不能按脱离场景树时的位置还原，否则复用为先古之民卡牌时会偏移'
}
$cost = $geometry::CostOffsets
if ($cost.GetCenter() -ne [Godot.Vector2]::Zero -or $cost.Size -ne [Godot.Vector2]::new(52,60)) {
    throw '普通牌的费用数字应保持原尺寸并对齐图标中心'
}
Write-Host '费用数字的锚点与回收定位静态检查通过。'
