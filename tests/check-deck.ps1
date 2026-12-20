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
$deck = $game.GetType("$ns.Screens.NDeckViewScreen", $true)
$piles = $game.GetType("$ns.Screens.NCardPileScreen", $true)
$inspect = $game.GetType("$ns.Screens.NInspectCardScreen", $true)
$grid = $game.GetType("$ns.Cards.NCardGrid", $true)
$kind = $game.GetType('MegaCrit.Sts2.Core.Entities.Cards.PileType',$true)
$patch = $mod.GetType('SpireSelect.Cards.DeckPatch',$true)
$details = $mod.GetType('SpireSelect.Cards.InspectionPatch',$true)
$opening = $mod.GetType('SpireSelect.Cards.InspectionOpenPatch',$true)
$layout = $mod.GetType('SpireSelect.Cards.DeckLayout',$true)
$flags = [Reflection.BindingFlags]'Instance,Public,NonPublic,DeclaredOnly'
foreach ($pair in @($patch,$grid,'SetCards'), @($details,$inspect,'UpdateCardDisplay'), @($opening,$inspect,'Open')) {
    $target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($pair[0])
    $method = $pair[1].GetMethod($pair[2],$flags)
    if (!$method -or $method.IsAbstract -or $target.declaringType -ne $pair[1] -or $target.methodName -cne $pair[2]) {
        throw "牌组或详情绑定失败 $pair"
    }
}
$params = $grid.GetMethod('SetCards').GetParameters()
if ($params[0].ParameterType -ne $patch.GetMethod('Before',[Reflection.BindingFlags]'NonPublic,Static').GetParameters()[1].ParameterType -or
    $params[1].ParameterType -ne $kind -or !$grid.GetMethod('SetScrollPosition') -or !$grid.GetProperty('YOffset').CanWrite -or
    $inspect.GetField('_cardTween',$flags).FieldType -ne [Godot.Tween] -or
    $inspect.GetField('_index',$flags).FieldType -ne [int] -or $inspect.GetField('_cards',$flags).FieldType.GenericTypeArguments[0].Name -ne 'CardModel' -or
    $deck.GetField('_sortingPriority',$flags).FieldType.GenericTypeArguments[0].Name -ne 'SortingOrders') {throw '游戏接口或排序字段不匹配'}
foreach ($type in [Enum]::GetValues($kind)) {
    if ($patch::Supports($deck,$type) -ne ($type.ToString() -eq 'Deck') -or
        $patch::Supports($piles,$type) -ne ($type.ToString() -in 'Draw','Discard','Exhaust') -or
        $patch::Supports($inspect,$type)) {throw "牌堆匹配范围异常 $type"}
}
# Inspect compiled call order without creating Godot objects or invoking game methods.
$view = $mod.GetType('SpireSelect.Cards.InspectionView',$true)
$finish = @([HarmonyLib.PatchProcessor]::GetOriginalInstructions($view.GetMethod('FinishOpen')) | Where-Object {$_.operand -is [Reflection.MethodInfo]} | ForEach-Object {$_.operand.Name})
if ($finish.IndexOf('Kill') -lt 0 -or $finish.IndexOf('set_Modulate') -le $finish.IndexOf('Kill') -or
    $finish.IndexOf('Update') -le $finish.IndexOf('set_Modulate')) {throw '详情打开后应停止弹性缩放、恢复可见并应用目标布局'}
$calls = @([HarmonyLib.PatchProcessor]::GetOriginalInstructions($view.GetMethod('Display')) | Where-Object {$_.operand -is [Reflection.MethodInfo]} | ForEach-Object {$_.operand.Name})
if ($calls.IndexOf('ReleaseOriginal') -lt 0 -or $calls.IndexOf('MutableClone') -le $calls.IndexOf('ReleaseOriginal') -or
    $calls.IndexOf('RemoveAllUpgrades') -le $calls.IndexOf('MutableClone') -or $calls -contains 'UpgradeInternal' -or
    $calls -notcontains 'SetPortraitTexture') {throw '升级对比必须先释放旧牌，再用副本绘制升级前的卡牌'}
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    foreach ($count in 0,1,2,4,5,6,7,9,10,11,12,13,18,21,30,60,121,300) {
        $p = [Activator]::CreateInstance($layout,[object[]]@([float]$size[0],[float]$size[1],$count))
        $columns = [math]::Floor(($p.ContentWidth+40)/280)
        if ($columns -ne $p.Columns -or $columns -lt 1 -or $p.Rows -ne [math]::Ceiling($count/$columns) -or
            ($count -eq 21 -and $columns -ne 6) -or ($count -eq 10 -and $columns -ne 5) -or
            ($count -le 12 -and $p.Travel -gt 0)) { throw "分列异常 $size / $count" }
        if (($columns*280-40+60)*$p.Zoom -gt $p.Track.Position.X*2-$p.Page.Width) { throw '悬停时卡牌覆盖滑条' }
        # 原版两侧按钮露出 160，滑入回弹和悬停放大时也要避开滚动网格。
        $gridLeft = $p.Grid.Position.X * $p.Page.Scale
        $gridRight = ($p.Grid.Position.X + $p.Grid.Size.X * $p.Zoom) * $p.Page.Scale
        if ($gridLeft -lt 190 -or $gridRight -gt $size[0]-190 -or
            $p.Track.End.X * $p.Page.Scale -gt $gridRight -or
            [math]::Abs($gridLeft + $gridRight - $size[0]) -gt .01) {throw "牌堆遮挡原版按钮 $size / $count"}
        $top = $p.Scroll(90000)
        $bottom = $p.Scroll(-90000)
        if ($count -gt 0) {
            $last = $bottom + $layout::Inset + ($p.Rows-1)*377.6 + 168.8
            if ($top + $layout::Inset - 42.2 -lt -.01 -or $last+211 -gt $p.Grid.Size.Y+.01 -or $last -lt 211) {
                throw "悬停时首末行越界 $size / $count"
            }
        }
        if ($p.Travel -gt 0) {
            if ([math]::Abs($p.Thumb($top).Position.Y - $p.Track.Position.Y) -gt .01 -or
                [math]::Abs($p.Thumb($bottom).End.Y - $p.Track.End.Y) -gt .01 -or
                $p.Thumb($bottom).Size.Y -lt 36) { throw '滑块未到达首尾' }
        } elseif ($p.Thumb(0).HasArea() -or $top -ne $bottom) {throw '短牌堆应居中并隐藏滑块'}
    }
    $bounds = [Godot.Rect2]::new(0,0,$p.Page.Width,$p.Page.Height)
    $controls = @($p.RemovalCost,$p.FooterNote,$p.Upgrade,$p.Track) + @(0..3 | ForEach-Object {$p.Sort($_)})
    if ($p.RemovalCost.GetCenter().Y -ne $p.Footer + 50) {throw "删牌费用未在底栏居中 $size"}
    for ($i=0;$i -lt $controls.Count;$i++) {
        if (!$bounds.Encloses($controls[$i])) {throw "控件越界 $size"}
        for ($j=0;$j -lt $i;$j++) {if ($controls[$i].Intersects($controls[$j])) {throw "控件重叠 $size"}}
    }
    foreach ($compare in $true,$false) {
        $card = [Godot.Vector2]::new(300,422) * $layout::Magnification($compare)
        $left = $p.Card($compare,$true) - $card/2
        $right = $p.Card($compare,$false) + $card/2
        if ($left.X -lt $p.Arrow($false).End.X -or $right.X -gt $p.Arrow($true).Position.X -or
            $left.Y -lt 120 -or $right.Y -gt $p.Footer -or ($compare -and $right.X-$left.X -lt 2*$card.X+84)) {throw "详情卡牌越界 $size"}
    }
    Write-Output "通过 $size / 牌组与牌堆首末行、排序、翻页和升级对比"
}
