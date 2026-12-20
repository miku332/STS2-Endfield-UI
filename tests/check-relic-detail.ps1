#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$nodes = 'MegaCrit.Sts2.Core.Nodes'
$screen = $game.GetType("$nodes.Screens.InspectScreens.NInspectRelicScreen", $true)
$tip = $game.GetType("$nodes.HoverTips.NHoverTipSet", $true)
$relic = $game.GetType('MegaCrit.Sts2.Core.Models.RelicModel', $true)
$patch = $mod.GetType('SpireSelect.Rewards.RelicDetailPatch',$true)
$layout = $mod.GetType('SpireSelect.Rewards.RelicDetailLayout',$true)
$private = [Reflection.BindingFlags]'Instance,NonPublic'
$static = [Reflection.BindingFlags]'Static,NonPublic'
$hook = $patch.GetMethod('Display',$static)
$info = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($patch)
if ($info.declaringType -ne $screen -or $info.methodName -cne 'UpdateRelicDisplay' -or
    !$hook.IsDefined([HarmonyLib.HarmonyPostfix],$false) -or $hook.GetParameters()[0].Name -cne '__instance' -or
    $hook.GetParameters()[0].ParameterType -ne $screen -or !$screen.GetMethod($info.methodName,$private).GetMethodBody()) {
    throw '遗物详情接入点不符'
}
$items = $patch.GetField('Items',$static).GetValue($null)
$index = $patch.GetField('Index',$static).GetValue($null)
$tips = $patch.GetField('Tips',$static).GetValue($null)
if ($items.DeclaringType -ne $screen -or $items.FieldType -ne [Collections.Generic.IReadOnlyList``1].MakeGenericType($relic) -or
    $index.DeclaringType -ne $screen -or $index.FieldType -ne [int] -or $tips.DeclaringType -ne $tip -or !$tips.IsStatic -or
    $tips.FieldType -ne [Collections.Generic.Dictionary``2].MakeGenericType([Godot.Control],$tip) -or
    !$game.GetType("$nodes.CommonUi.NGoldArrowButton",$true).IsSubclassOf($game.GetType("$nodes.GodotExtensions.NButton",$true))) {
    throw '翻页、提示框或遗物列表接口不符'
}
# 验证五个入口仍直接调用同一 Open 方法，不实例化游戏对象。
$open = $screen.GetMethod('Open',[type[]]@($items.FieldType,$relic))
$token = [Convert]::ToHexString([BitConverter]::GetBytes($open.MetadataToken))
$callers = @{
    'Relics.NRelicInventory' = 'OnRelicClicked'
    'Multiplayer.NMultiplayerPlayerExpandedState' = 'OnRelicClicked'
    'Screens.Shops.NMerchantRelic' = 'OnPreview'
    'Screens.RunHistoryScreen.NRelicHistory' = 'OnRelicClicked'
    'Screens.RelicCollection.NRelicCollectionCategory' = 'OnRelicEntryPressed'
}
foreach ($name in $callers.Keys) {
    $method = $game.GetType("$nodes.$name",$true).GetMethod($callers[$name],$private)
    if ([Convert]::ToHexString($method.GetMethodBody().GetILAsByteArray()) -notmatch "(28|6F)$token") {
        throw "遗物详情入口已变化 $name"
    }
}
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $zoom = [math]::Min($w/1920,$h/1080)
    $viewport = [Godot.Vector2]::new($w/$zoom,$h/$zoom)
    $bounds = [Godot.Rect2]::new([Godot.Vector2]::Zero,$viewport)
    foreach ($height in 0,120,146,147,360,900) {
        foreach ($cards in $false,$true) {
            $page = [Activator]::CreateInstance($layout,[object[]]@($viewport,[float]$height,$cards))
            $panel = $page.Panel
            $left = $page.Arrow($false)
            $right = $page.Arrow($true)
            $tooltip = [Godot.Rect2]::new($page.TipAnchor.End.X,$page.TipAnchor.Position.Y,360,$height)
            if (!$panel.GetCenter().IsEqualApprox($viewport/2) -or $panel.Position.Y -lt 65 -or $panel.End.Y+108 -gt $viewport.Y -or
                !$bounds.Encloses($left) -or !$bounds.Encloses($right) -or $left.Intersects($right) -or
                $panel.Intersects($left) -or $panel.Intersects($right) -or $right.Intersects($tooltip) -or
                $tooltip.End.X -gt $viewport.X -or $page.Below -ne ($cards -or $height -gt 146*$page.Scale) -or
                ($page.Below -and $right.Position.Y -lt $panel.End.Y)) { throw "遗物详情布局异常 $w x $h / $height / $cards" }
            $cases++
        }
    }
}
Write-Output "遗物详情检查通过，覆盖 5 个原版入口、提示与翻页接口、$cases 组窗口和提示布局。"
