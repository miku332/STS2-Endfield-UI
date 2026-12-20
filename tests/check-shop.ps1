#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$layout = $mod.GetType('SpireSelect.Shops.ShopLayout', $true)
$patch = $mod.GetType('SpireSelect.Shops.ShopPatch', $true)
$screen = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantInventory', $true)
$target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($patch)
$prefix = $patch.GetMethod('Prefix', [Reflection.BindingFlags]'NonPublic,Static')
$open = $screen.GetMethod('Open')
if ($target.declaringType -ne $screen -or $target.methodName -cne 'Open' -or !$open -or
    $open.IsStatic -or $open.GetParameters().Count -or $prefix.ReturnType -ne [void] -or
    $prefix.GetParameters().Count -ne 1 -or $prefix.GetParameters()[0].Name -cne '__instance' -or
    $prefix.GetParameters()[0].ParameterType -ne $screen) { throw '商店打开方法签名不匹配' }

# 卡牌子类另有同名字段，必须取消基类接收焦点时创建的缩放动画。
$item = $mod.GetType('SpireSelect.Shops.ShopItem', $true)
$slot = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantSlot', $true)
$hover = $item.GetField('HoverTween', [Reflection.BindingFlags]'Static,NonPublic').GetValue($null)
if (!$hover -or $hover.DeclaringType -ne $slot -or $hover.Name -cne '_hoverTween' -or
    $hover.FieldType -ne [Godot.Tween] -or $hover.IsStatic) { throw '商店悬停动画字段不匹配' }

# 原版移牌图标含透明留白。按可见区域检查尺寸和中心，防止整数除法将图标缩为零。
$coinScale = $layout::RemovalScale(592) * $layout::SlotScale
$coinCenter = $layout::RemovalOffset * $layout::SlotScale + [Godot.Vector2]::new(0,43) * $coinScale
if ([math]::Abs(470 * $coinScale - 126) -gt 1 -or [math]::Abs(486 * $coinScale - 130) -gt 1 -or
    $coinCenter.DistanceTo([Godot.Vector2]::new(-144,0)) -gt 1) { throw '商店移牌图标尺寸或中心偏移' }

# 检查固定缩放下的点击区与绘制区重合，且不会覆盖相邻商品、顶栏或返回区。
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $zoom = [math]::Min($w / 1920,$h / 1080)
    foreach ($scale in 1,$zoom) {
        $screenSize = [Godot.Vector2]::new($w / $scale,$h / $scale)
        $fit = $layout::Fit($screenSize,$true)
        $boxes = @()
        foreach ($i in 0..13) {
            $box = $layout::Area($i)
            $hit = $layout::Hitbox($i)
            $anchor = $layout::Anchor($i)
            if (!($anchor + $hit.Position * .8).IsEqualApprox($box.Position) -or
                !($anchor + $hit.End * .8).IsEqualApprox($box.End)) { throw "商品 $i 点击位置偏移" }
            if ($i -lt 7 -and ($box.Size.X -ne 225 -or $box.Size.Y -lt (422 * .75 + 47))) { throw '卡框或价格越界' }
            $start = $fit.Origin + $box.Position * $fit.Scale
            $end = $fit.Origin + $box.End * $fit.Scale
            # 原版返回键从左边缘滑入，包括回弹和悬停放大的余量。
            if ($start.X -lt 190) {throw "商品 $i 侵入原版返回区 $w x $h"}
            if ($end.X -gt $screenSize.X -or $start.Y -lt (150 * $fit.Scale) -or
                $end.Y -gt ($screenSize.Y - 145 * $fit.Scale)) { throw "商品 $i 越界 $w x $h" }
            foreach ($other in $boxes) { if ($other.Intersects($box)) { throw "商品 $i 重叠" } }
            $boxes += $box
            $cases++
        }
    }
}

# 每行遍历全部 128 种库存状态，另一行为空时不应把焦点送到隐藏商品。
foreach ($row in 0,1) {
    foreach ($mask in 0..127) {
        $stock = $mask -shl (7 * $row)
        $live = @(0..13 | Where-Object { $stock -band (1 -shl $_) })
        for ($j = 0; $j -lt $live.Count; $j++) {
            $i = $live[$j]
            if ($layout::Neighbor($i,'Left',$stock) -ne $live[$j-1] -or
                $layout::Neighbor($i,'Right',$stock) -ne $live[($j+1)%$live.Count] -or
                $layout::Neighbor($i,'Top',$stock) -ne $i -or $layout::Neighbor($i,'Bottom',$stock) -ne $i) {
                throw "售罄后导航错误 $stock / $i"
            }
        }
        if (!$live.Count) { continue }
        $side = if ($row) { 'Bottom' } else { 'Top' }
        foreach ($column in 0..6) {
            $i = (1 - $row) * 7 + $column
            $x = $layout::Area($i).GetCenter().X
            $next = $layout::Neighbor($i,$side,($stock -bor (1 -shl $i)))
            $dist = [math]::Abs($layout::Area($next).GetCenter().X - $x)
            if ($next -notin $live) { throw '换行落到售罄商品' }
            foreach ($k in $live) {
                if ([math]::Abs($layout::Area($k).GetCenter().X - $x) -lt $dist) { throw '换行未选择最近商品' }
            }
        }
    }
}
Write-Output "通过商店接入、悬停动画字段、移牌图标、$cases 个商品位置与点击范围、两排各 128 种库存状态下的导航检查。"

# 特殊事件复用基类的 Open，但库存、父节点和导航与普通商店不同。
$eventShop = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.Shops.NFakeMerchantInventory', $true)
$room = $game.GetType('MegaCrit.Sts2.Core.Nodes.Events.Custom.NFakeMerchant', $true)
$eventLayout = $mod.GetType('SpireSelect.Shops.FakeShopLayout', $true)
if ($eventShop.GetMethod('Open').DeclaringType -ne $screen -or $room.GetProperty('Inventory').PropertyType -ne $screen -or
    !$room.GetProperty('MerchantButton') -or $eventLayout::Count -ne 6 -or $eventLayout::Columns -ne 3) {
    throw '特殊事件商店入口或库存结构变化'
}
$places = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    foreach ($zoom in 1,[math]::Min($w / 1920,$h / 1080)) {
        $viewport = [Godot.Vector2]::new($w / $zoom,$h / $zoom)
        $fit = $layout::Fit($viewport,$false)
        $boxes = @()
        foreach ($i in 0..5) {
            $box = $eventLayout::Area($i)
            $hit = $eventLayout::Hitbox($i)
            $anchor = $eventLayout::Anchor($i)
            $expected = [Godot.Vector2]::new(648 + ($i % 3 + .5) * 1184 / 3, 373 + [math]::Floor($i / 3) * 332)
            if ($anchor.DistanceTo($expected) -gt .01 -or
                !($anchor + $hit.Position * $layout::SlotScale).IsEqualApprox($box.Position) -or
                !($anchor + $hit.End * $layout::SlotScale).IsEqualApprox($box.End)) { throw "事件商店商品 $i 点击偏移" }
            $margin = $eventLayout::IconSize / 2
            if (!$box.HasPoint($anchor - [Godot.Vector2]::new($margin,$margin)) -or
                !$box.HasPoint($anchor + [Godot.Vector2]::new(78,185))) { throw '遗物或价格超出点击区域' }
            $start = $fit.Origin + $box.Position * $fit.Scale
            $end = $fit.Origin + $box.End * $fit.Scale
            if ($start.X -lt $fit.Origin.X + 648 * $fit.Scale -or $end.X -gt $viewport.X -or
                $start.Y -lt $fit.Origin.Y + 260 * $fit.Scale -or $end.Y -gt $viewport.Y - 145 * $fit.Scale) {
                throw "事件商品 $i 越界 $w x $h"
            }
            foreach ($other in $boxes) { if ($other.Intersects($box)) { throw "事件商品 $i 重叠" } }
            $boxes += $box
            $places++
        }
    }
}
# 遍历全部售罄组合。沿指定方向选最近在售项，边界不循环，不允许跳到空位。
$moves = 0
foreach ($mask in 0..63) {
    $live = @(0..5 | Where-Object { $mask -band (1 -shl $_) })
    foreach ($i in $live) {
        $origin = $eventLayout::Anchor($i)
        foreach ($side in 'Left','Right','Top','Bottom') {
            $next = $eventLayout::Neighbor($i,$side,$mask)
            $valid = @($live | Where-Object {
                $delta = $eventLayout::Anchor($_) - $origin
                switch ($side) {
                    'Left' { $delta.Y -eq 0 -and $delta.X -lt 0 }
                    'Right' { $delta.Y -eq 0 -and $delta.X -gt 0 }
                    'Top' { $delta.Y -lt 0 }
                    'Bottom' { $delta.Y -gt 0 }
                }
            })
            if (!$valid.Count) { $valid = @($i) }
            if ($next -notin $valid) { throw "事件商店导航错误 $mask / $i / $side" }
            foreach ($candidate in $valid) {
                if ($origin.DistanceTo($eventLayout::Anchor($candidate)) + .01 -lt $origin.DistanceTo($eventLayout::Anchor($next))) {
                    throw '事件商店未选择最近的在售商品'
                }
            }
            $moves++
        }
    }
}
Write-Output "通过特殊事件商店入口、$places 个商品位置与点击范围、64 种库存组合、$moves 个导航方向检查。"
