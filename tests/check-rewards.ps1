#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$layout = $mod.GetType('SpireSelect.Rewards.RewardLayout', $true)
$patch = $mod.GetType('SpireSelect.Rewards.RewardsPatch', $true)
$view = $mod.GetType('SpireSelect.Rewards.RewardsView', $true)
$screen = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.NRewardsScreen', $true)
$proceed = $game.GetType('MegaCrit.Sts2.Core.Nodes.CommonUi.NProceedButton', $true)
$tip = $game.GetType('MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet', $true)
$align = $game.GetType('MegaCrit.Sts2.Core.HoverTips.HoverTipAlignment', $true)
$set = $game.GetType('MegaCrit.Sts2.Core.Rewards.RewardsSet', $true)
$field = $patch.GetField('Set', [Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
if ($field.Name -cne '_rewardsSet' -or $field.FieldType -ne $set -or $field.DeclaringType -ne $screen -or $field.IsStatic) {
    throw '奖励来源字段不匹配'
}
# 检查实际游戏程序集中的重载及补丁参数，不执行原版方法。
$selection = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NCardRewardSelectionScreen', $true)
$alternative = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NCardRewardAlternativeButton', $true)
$targets = @{
    CardTitle = @($selection, '_Ready', [void], '__instance', $selection)
    Alternative = @($alternative, '_Ready', [void], '__instance', $alternative)
    PrepareScreen = @($screen, '_Ready', [void], '__instance', $screen, '__state', $view.MakeByRefType())
    Ready = @($screen, '_Ready', [void], '__state', $view)
    AlignRewardTip = @($tip, 'SetAlignment', [bool], '__instance', $tip, '__0', [Godot.Control], '__1', $align)
}
foreach ($name in $targets.Keys) {
    $hook = $patch.GetMethod($name, [Reflection.BindingFlags]'NonPublic,Static')
    $spec = $targets[$name]
    $info = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($hook)
    $kind = if ($name -in 'PrepareScreen','AlignRewardTip') { [HarmonyLib.HarmonyPrefix] } else { [HarmonyLib.HarmonyPostfix] }
    if (!$hook.IsDefined($kind,$false) -or $info.declaringType -ne $spec[0] -or $info.methodName -cne $spec[1] -or
        $hook.ReturnType -ne $spec[2]) { throw "奖励补丁声明不匹配 $name" }
    $signature = [type[]]@()
    if ($name -eq 'AlignRewardTip') {
        $signature = $info.argumentTypes
        if ($signature.Count -ne 2 -or $signature[0] -ne [Godot.Control] -or $signature[1] -ne $align -or
            !$tip.GetMethod('SetAlignment',[type[]]@([Godot.Rect2],$align))) { throw '提示框对齐重载错误' }
    }
    $original = $spec[0].GetMethod($spec[1],[Reflection.BindingFlags]'Public,NonPublic,Instance',$null,$signature,$null)
    if (!$original.GetMethodBody() -or $original.DeclaringType -ne $spec[0] -or $original.ReturnType -ne [void]) {
        throw "游戏接入方法不匹配 $name"
    }
    $parameters = $hook.GetParameters()
    if ($parameters.Count * 2 + 3 -ne $spec.Count) { throw "参数数量错误 $name" }
    for ($i=0; $i -lt $parameters.Count; $i++) {
        if ($parameters[$i].Name -cne $spec[3+2*$i] -or $parameters[$i].ParameterType -ne $spec[4+2*$i]) {
            throw "补丁参数错误 $name"
        }
    }
}
# 奖励继续按钮保留游戏自己的滑入滑出位置。继续、跳过与重掷不得改写原版热区。
foreach ($method in $patch.GetMethods([Reflection.BindingFlags]'NonPublic,Static')) {
    $spec = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($method)
    if ($spec.declaringType -eq $proceed -and $spec.methodName -in 'get_ShowPos','get_HidePos') {throw '奖励页覆盖了继续按钮的原版位置'}
}
$choice = $mod.GetType('SpireSelect.Rewards.CardRewardView',$true)
foreach ($method in $view.GetMethod('AttachProceed'),$choice.GetMethod('Button'),$choice.GetMethod('StyleChoice',[Reflection.BindingFlags]'NonPublic,Static')) {
    foreach ($op in [HarmonyLib.PatchProcessor]::GetOriginalInstructions($method)) {
        if ($op.operand -is [Reflection.MethodInfo] -and $op.operand.Name -in 'set_Position','set_Size','set_CustomMinimumSize','set_Scale','set_PivotOffset') {
            throw "奖励按钮被重新定位或缩放 $method"
        }
    }
}
$types = @{ Gold = 'GOLD'; Potion = 'POTION'; Relic = 'RELIC'; Card = 'CARD REWARD'; SpecialCard = 'CARD REWARD';
    CardRemoval = 'CARD REMOVAL'; CardUpgrade = 'CARD UPGRADE' }
foreach ($type in $types.Keys) {
    if ($layout::Category($game.GetType("MegaCrit.Sts2.Core.Rewards.${type}Reward",$true)) -cne $types[$type]) {
        throw "奖励类别不符 $type"
    }
}
if ($layout::Category($game.GetType('MegaCrit.Sts2.Core.Rewards.LinkedRewardSet',$true)) -or $layout::Category([object])) {
    throw '联动或未知奖励应回退原版'
}
# OfferCustom 不记录房间，限定原版事件和打开列表之前的界面。
$events = 'BattlewornDummy','BrainLeech','ColorfulPhilosophers','CrystalSphere','DrowningBeacon','EndlessConveyor',
    'PotionCourier','PunchOff','TheFutureOfPotions','TheLegendsWereTrue','Trial','WarHistorianRepy','Wellspring',
    'WhisperingHollow','WuppyInTrouble'
$sphere = $game.GetType('MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere.NCrystalSphereScreen',$true)
foreach ($name in $events) {
    $model = $game.GetType("MegaCrit.Sts2.Core.Models.Events.$name",$true)
    if (!$patch::IsEventReward($model,$null,1,$false) -or
        $patch::IsEventReward($model,$sphere,4,$false) -ne ($name -eq 'CrystalSphere') -or
        $patch::IsEventReward($model,$screen,1,$false) -or $patch::IsEventReward($model,$selection,2,$false) -or
        $patch::IsEventReward($model,$null,0,$false) -or $patch::IsEventReward($model,$null,1,$true)) {
        throw "事件来源或嵌套奖励识别错误 $name"
    }
}
if ($patch::IsEventReward($null,$null,1,$false) -or $patch::IsEventReward([object],$null,1,$false) -or
    $patch::IsEventReward($game.GetType('MegaCrit.Sts2.Core.Models.Events.FakeMerchant',$true),$null,1,$false) -or
    $layout::Subtitle($true) -cne 'EVENT REWARDS' -or $layout::Subtitle($false) -cne 'COMBAT REWARDS') {
    throw '事件与战斗奖励标题或其他房间回退不符'
}
foreach ($fade in 0,.25,.5,.75,1) {
    $opacity = .85 * $fade
    $brightness = (1 - $opacity) * $layout::EventLight($opacity)
    if ([math]::Abs($brightness - .31) -gt .001) { throw '原版背景淡入期间事件奖励亮度补偿不符' }
}
$zoom = $layout::Zoom
$origin = [Godot.Vector2]::new(36,35)
$mask = $layout::MaskPosition($origin)
$first = $mask + $origin * $zoom
if (!$first.IsEqualApprox([Godot.Vector2]::new(21,99)) -or [math]::Abs(402*$zoom - 486) -gt 0.01 -or
    [math]::Abs(86*$zoom - 104) -gt .1 -or [math]::Abs($layout::Gap*$zoom - 14) -gt 1) { throw '奖励条与选定预览不符' }
$track = $layout::Track
$paint = $mod.GetType('SpireSelect.OptionDrawing', $true)
$native = $game.GetType('MegaCrit.Sts2.Core.Nodes.GodotExtensions.NScrollbar', $true)
foreach ($name in 'MousePressed','MouseReleased') {
    $params = $native.GetEvent($name).EventHandlerType.GetMethod('Invoke').GetParameters()
    if ($params.Count -ne 1 -or $params[0].ParameterType -ne [Godot.InputEvent]) { throw "滚动信号不符 $name" }
}
if ($layout::TipGap($false) -ne 24 -or $track.Position.X -lt $first.X + 486 + 10 -or
    $track.Size.X -lt 45 -or $track.Position.Y -ne $first.Y -or [Math]::Abs($track.Size.Y - 400*$zoom) -gt .01 -or
    $first.X + 486 + $layout::TipGap($true) -lt $track.GetCenter().X + 36 + 8) {
    throw '搜刮轨道与奖励条未对齐或被提示框遮挡'
}
# 领取时列表可连续缩短，滑块按实际偏移跟随，越过上下限时留在轨道内。
foreach ($count in 12,6,5,4,3,1,0) {
    $height = [Math]::Max(0,98*$count - 12)
    $travel = [Math]::Max(0,$height - 400)
    foreach ($step in -1,0,.25,.5,.75,1,2) {
        $ratio = $layout::ScrollRatio((35 - $step * $travel), $height)
        $expected = $count -le 4 ? 0 : [Math]::Clamp([double]$step,0.0,1.0)
        $thumb = $paint::ScrollThumb($track,$ratio,(72/$track.Size.Y))
        if ([Math]::Abs($ratio - $expected) -gt .001 -or $thumb.Size.X -ne 9 -or
            [Math]::Abs($thumb.Position.Y - (99 + $expected * ($track.Size.Y - 72))) -gt .01 -or
            $thumb.End.Y -gt $track.End.Y + .01) { throw "奖励滑块位置异常 $count / $step" }
    }
    if ($count -le 4 -and $layout::ScrollRatio(-450,$height) -ne 0) { throw '短列表残留滚动偏移' }
}
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $scale = [math]::Min($w / 1920,$h / 1080)
    $viewport = [Godot.Vector2]::new($w / $scale,$h / $scale)
    $window = $viewport / 2 - [Godot.Vector2]::new(264,304)
    $proceedAt = [Godot.Vector2]::new($viewport.X * 1583/1920,$viewport.Y * 764/1080)
    $rowStart = ($window + $first).X
    $rowEnd = $rowStart + 486
    if ([math]::Abs($rowStart + 243 - $viewport.X/2) -gt .01 -or $rowEnd -ge $proceedAt.X -or
        ($window + $layout::Header).Y -lt 120) { throw "奖励布局越界 $w x $h" }
    foreach ($scrolling in $true,$false) {
        $right = $layout::TipFitsRight($rowEnd,$viewport.X,$scrolling)
        if (($right -and $rowEnd + $layout::TipGap($scrolling) + 360 -gt $proceedAt.X - 40) -or
            (!$right -and $rowStart -lt 384)) {throw "提示与原版继续按钮重叠或越界 $size"}
    }
    foreach ($count in 1..12) {
        $height = 86*$count + ($count-1)*$layout::Gap
        if (($height -ge 400) -ne ($count -gt 4)) { throw "原版滚动阈值错误 $count" }
        $bottom = $height + 35 - [math]::Max(0, $height - 400)
        if ($bottom -gt 484 - 3 -or $bottom -lt 86 -or ($window + $mask).Y + $bottom*$zoom -ge $viewport.Y) {
            throw "滚动到底部时末项越界 $count / $w x $h"
        }
        $cases++
    }
}
Write-Output "战斗与事件奖励检查通过，覆盖 $($targets.Count) 个补丁声明、15 个事件、7 种奖励、嵌套与联动回退、背景和 $cases 组列表及按钮布局。"
