#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$ns = 'MegaCrit.Sts2.Core.Nodes'
$patch = $mod.GetType('SpireSelect.Cards.CardActionPatch',$true)
$grid = $game.GetType("$ns.Cards.NCardGrid",$true)
$target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($patch)
if ($target.declaringType -ne $grid -or $target.methodName -cne 'SetCards' -or
    $grid.GetMethod('SetCards').GetParameters()[0].ParameterType -ne $patch.GetMethod('Before',[Reflection.BindingFlags]'NonPublic,Static').GetParameters()[1].ParameterType) {
    throw '选牌网格入口不匹配'
}
$types = @{NDeckUpgradeSelectScreen='Upgrade'; NDeckTransformSelectScreen='Transform'; NDeckEnchantSelectScreen='Enchant';
    NDeckCardSelectScreen='Select'; NCombatPileCardSelectScreen='Combat'}
foreach ($name in $types.Keys) {
    $type = $game.GetType("$ns.Screens.CardSelection.$name",$true)
    $fields = [Reflection.BindingFlags]'NonPublic,Instance,DeclaredOnly'
    if ($patch::Identify($type,'card_selection','TO_DISCARD').ToString() -cne $types[$name] -or
        $type.GetField('_prefs',$fields).FieldType.Name -ne 'CardSelectorPrefs' -or
        $type.GetField('_selectedCards',$fields).FieldType -ne [Collections.Generic.HashSet[MegaCrit.Sts2.Core.Models.CardModel]]) {throw "选牌字段不匹配 $name"}
    if ($name -eq 'NCombatPileCardSelectScreen' -and $type.GetField('_pile',$fields).FieldType.Name -ne 'CardPile') {throw '牌堆读取失败'}
    if (($patch::Identify($type,'card_selection','TO_REMOVE').ToString() -eq 'Remove') -ne ($name -eq 'NDeckCardSelectScreen') -or
        $patch::Identify($type,'cards','TO_REMOVE').ToString() -eq 'Remove') {throw "误用移除确认 $name"}
}
if ($null -ne $patch::Identify($game.GetType("$ns.Screens.NDeckViewScreen",$true),'card_selection','TO_REMOVE')) {throw '不应接管牌组浏览'}
$bundle = $game.GetType("$ns.Screens.CardSelection.NChooseABundleSelectionScreen",$true)
$bundlePatch = $mod.GetType('SpireSelect.Cards.BundlePatch',$true)
$bundleLayout = $mod.GetType('SpireSelect.Cards.BundleLayout',$true)
$target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($bundlePatch)
if ($target.declaringType -ne $bundle -or $target.methodName -cne '_Ready' -or !$bundle.GetMethod('_Ready',$fields -bor [Reflection.BindingFlags]::Public)) {throw '卡牌包入口不匹配'}
$deck = $mod.GetType('SpireSelect.Cards.DeckLayout',$true)
$layout = $mod.GetType('SpireSelect.Cards.ActionLayout',$true)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $p = [Activator]::CreateInstance($deck,[object[]]@([float]$size[0],[float]$size[1],12))
    $a = [Activator]::CreateInstance($layout,[object[]]@($p))
    $footer = [Godot.Rect2]::new(0,$p.Footer,$p.Page.Width,100)
    $keys = @($a.Peek,$p.Upgrade)
    for ($i=0;$i -lt $keys.Count;$i++) {
        if (!$footer.Encloses($keys[$i])) {throw "底栏越界 $size"}
        for ($j=0;$j -lt $i;$j++) {if ($keys[$i].Intersects($keys[$j])) {throw "按钮重叠 $size"}}
    }
    if ($a.Removed.X + 213 -gt $p.Mid -or $a.Removed.X -lt 213) {throw '移除卡牌越界'}
    foreach ($count in 1,2,3,4,6,12,20) {
        foreach ($pair in $true,$false) {
            $zoom = if ($pair) {$a.PairScale($count)} else {$a.RowScale($count)}
            $edge = $p.SideInset - .01
            for ($i=0;$i -lt $count;$i++) {
                $point = if ($pair) {$a.Pair($false,$i,$count)} else {$a.Row($i,$count)}
                if ($point.X - 150*$zoom -lt $edge -or $point.Y - 211*$zoom -lt 255 -or $point.Y + 211*$zoom -gt $p.Footer) {throw "卡牌重叠或越界 $size / $count"}
                $edge = $point.X + 150*$zoom
                if ($pair -and ($edge -gt $p.Mid-60 -or [math]::Abs($point.X+$a.Pair($true,$count-1-$i,$count).X-$p.Page.Width) -gt .01)) {throw '对比卡牌没有给箭头留出空间'}
            }
            if ($edge -gt $p.Page.Width-$p.SideInset+.01) {throw '预览卡牌遮挡原版确认键'}
        }
    }
    foreach ($groups in 1,2,3,4) {
        foreach ($count in 1,2,3,4,6) {
            $pack = [Activator]::CreateInstance($bundleLayout,[object[]]@($p,$groups,$count))
            $previous = 0
            for ($i=0;$i -lt $groups;$i++) {
                $area = $pack.Area($i)
                if ($area.Position.X -lt $previous -or $area.End.X -gt $p.Page.Width -or $area.Position.Y -lt 205 -or $area.End.Y -gt $p.Footer) {throw '卡牌包热区越界或重叠'}
                # 游戏以 1920 × 1080 为基准，跳过从中心下方 272 滑到 322。
                $skip = [Godot.Rect2]::new($p.Mid-142,$p.Page.Height/2+270,295,134)
                if ($area.Intersects($skip) -or $skip.Intersects($footer)) {throw "卡牌包遮挡原版跳过键 $size"}
                $previous = $area.End.X
                $edge = $area.Position.X
                for ($j=0;$j -lt $count;$j++) {
                    $center = $pack.Card($i,$j,$count)
                    if ($center.X - 150*$pack.Zoom -lt $edge -or $center.Y - 211*$pack.Zoom -lt $area.Position.Y+70 -or $center.Y + 211*$pack.Zoom -gt $area.End.Y) {throw '卡牌包内容越界或重叠'}
                    $edge = $center.X + 150*$pack.Zoom
                }
                if ($edge -gt $area.End.X) {throw '卡牌包最右卡超出热区'}
            }
        }
    }
    Write-Output "通过 $size / 选牌、底栏、移除、多张对比及卡牌包"
}
