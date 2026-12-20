#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$layout = $mod.GetType('SpireSelect.Events.EventLayout', $true)
$text = $mod.GetType('SpireSelect.Events.EventText', $true)
$patch = $mod.GetType('SpireSelect.Events.EventPatch', $true)
$screen = $game.GetType('MegaCrit.Sts2.Core.Nodes.Events.NEventLayout', $true)
$model = $game.GetType('MegaCrit.Sts2.Core.Models.EventModel', $true)
$option = $game.GetType('MegaCrit.Sts2.Core.Events.EventOption', $true)

# 只检查声明，不安装补丁，也不调用游戏方法。
if ([HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($patch).declaringType -ne $screen) {
    throw '事件补丁目标类型错误'
}
$signatures = @{ SetEvent = $model; AddOptions = [Collections.Generic.IEnumerable``1].MakeGenericType($option) }
foreach ($hook in $patch.GetMethods([Reflection.BindingFlags]'Public,NonPublic,Static,DeclaredOnly')) {
    if ($hook.Name -cin 'Prepare','Cleanup','TargetMethod','TargetMethods') { throw "与 Harmony 辅助方法重名 $hook" }
    if (!$hook.IsDefined([HarmonyLib.HarmonyPatch], $false)) { continue }
    $name = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($hook).methodName
    $method = $screen.GetMethod($name)
    $argsInfo = $hook.GetParameters()
    if (!$hook.IsDefined([HarmonyLib.HarmonyPostfix], $false) -or !$method -or $method.IsStatic -or
        $method.GetParameters().Count -ne 1 -or $method.GetParameters()[0].ParameterType -ne $signatures[$name] -or
        $argsInfo[0].ParameterType -ne $screen -or $argsInfo[0].Name -cne '__instance' -or
        ($name -eq 'SetEvent' -and ($argsInfo.Count -ne 2 -or $argsInfo[1].Name -cne '__0' -or $argsInfo[1].ParameterType -ne $model)) -or
        ($name -eq 'AddOptions' -and $argsInfo.Count -ne 1)) { throw "事件接入点不匹配 $name" }
    $signatures.Remove($name)
}
if ($signatures.Count) { throw '缺少事件接入点' }

foreach ($case in @(@('gold','选项','[blue]1[/blue]'), @('red','锁定','[b]条件[/b]'), @('gold','继续',''))) {
    $tag,$title,$body = $case
    $parts = $text::Split("[$tag][b]$title[/b][/$tag]`n$body")
    if ($parts.Item1 -cne $title -or $parts.Item2 -cne $body) { throw "按钮分栏错误 $title" }
}
foreach ($raw in '只有说明',"[gold][b][sine]选项[/sine][/b][/gold]`n正文",'[red][b]不完整') {
    $parts = $text::Split($raw)
    if ($parts.Item1 -or $parts.Item2 -cne $raw) { throw '未知格式的选项应保留全文' }
}
$raw = '[sine][purple]内容[/purple][/sine][img]icon[/img][gold][b]1[/b][/gold]'
$light = $text::OnLight($raw)
if ($light -cne '[sine][color=#71349b]内容[/color][/sine][img]icon[/img][color=#805512][b]1[/b][/color]' -or
    $text::OnLight($light) -cne $light) { throw '富文本嵌套或重复改色错误' }
if ($layout::Divider(90,62) -ne 196 -or $layout::Divider(177,122) -ne 271 -or
    $layout::Divider(300,206) -ne 328 -or $layout::Divider(500,345) -ne 0) {
    throw '选项标题宽度未适配'
}

# expand 模式按逻辑视口计算。按短页、长页、投票页、继续页的顺序检查。
$portrait = [Godot.Vector2]::new(2560,1200)
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $zoom = [math]::Min($w / 1920,$h / 1080)
    $box = [Godot.Vector2]::new($w / $zoom,$h / $zoom)
    foreach ($page in @(@(2,280,0),@(4,490,0),@(5,550,28),@(1,280,0))) {
        $rows,$story,$votes = $page
        $height = 164 + $story + 28 + 24 + ($rows * (102 + $votes)) + ($rows - 1) * 14
        if ($votes) { $height += 56 }
        $content = [Godot.Vector2]::new(766,$height)
        $fit = $layout::Fit($box,$portrait,$content)
        $edge = $fit.Column + $content * $fit.Scale
        $art = $fit.ArtOrigin + $portrait * $fit.ArtScale
        if ($fit.Column.X -lt $fit.Seam + 60 -or $edge.X -gt $box.X - 60 -or $fit.Column.Y -lt 120 -or
            $edge.Y -gt $box.Y - 40 -or $fit.ArtOrigin.X -gt -23 -or $fit.ArtOrigin.Y -gt 61 -or
            $art.Y -lt $box.Y + 23 -or $art.X -lt $fit.Seam + 23 -or $fit.Scale -le 0 -or $fit.Scale -gt 1 -or
            ($rows -le 2 -and $fit.Scale -ne 1)) { throw "事件布局越界 $size $page" }
        if ($w -eq 1920 -and $h -eq 1080 -and $rows -eq 2 -and ($fit.Seam -ne 967 -or $fit.Column.X -ne 1054)) {
            throw '基准分辨率的插画和正文未对齐'
        }
        $cases++
    }
}
Write-Host "事件 2 个接入点、选项分栏、富文本及多种分辨率的 $cases 组页面边界检查通过。"

# 先古之民与内嵌战斗事件沿用原版按钮。校验加载方法、游戏焦点信号和绘制范围，不创建游戏节点。
$framePatch = $mod.GetType('SpireSelect.Events.EventOptionFramePatch', $true)
$frame = $mod.GetType('SpireSelect.Events.EventOptionFrame', $true)
$button = $game.GetType('MegaCrit.Sts2.Core.Nodes.Events.NEventOptionButton', $true)
$target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($framePatch)
$ready = $button.GetMethod('_Ready', [Reflection.BindingFlags]'Instance,Public,DeclaredOnly')
$postfix = $framePatch.GetMethod('AfterReady', [Reflection.BindingFlags]'Static,NonPublic')
if ($target.declaringType -ne $button -or $target.methodName -cne '_Ready' -or !$ready -or
    $ready.GetParameters().Count -ne 0 -or !$postfix.IsDefined([HarmonyLib.HarmonyPostfix], $false) -or
    $postfix.GetParameters().Count -ne 1 -or $postfix.GetParameters()[0].Name -cne '__instance' -or
    $postfix.GetParameters()[0].ParameterType -ne $button) { throw '事件选项框接入点不匹配' }
if (!$button.GetEvent('Focused') -or !$button.GetEvent('Unfocused') -or
    !$button.GetProperty('IsFocused', [Reflection.BindingFlags]'Instance,NonPublic')) { throw '缺少原版按钮焦点信号或状态' }
$combat = $game.GetType('MegaCrit.Sts2.Core.Nodes.Events.NCombatEventLayout', $true)
if (!$combat.IsSubclassOf($screen) -or !$combat.GetMethod('HideEventVisuals') -or
    !$button.GetMethod('RefreshVotes')) { throw '内嵌战斗事件隐藏或投票接口不匹配' }
foreach ($type in 'Default','Custom','Ancient','Combat') {
    foreach ($language in 'zhs','eng','jpn',$null) {
        $expected = $type -in 'Ancient','Combat' -and $language -in 'zhs','eng'
        if ($framePatch::Supports($type,$language) -ne $expected) { throw "事件样式范围错误 $type $language" }
    }
}
# 原版先古行间距为 -4，内嵌战斗为 4。只缩进底板，保留原有 74 像素文字区。
foreach ($size in @(@(1000,100,-4),@(900,100,-4),@(1000,138,-4),@(1200,168,-4),@(800,100,4),@(800,138,4))) {
    $w,$h,$gap = $size
    $rect = $frame::Bounds([Godot.Vector2]::new($w,$h))
    $paintGap = $h + $gap + $rect.Position.Y - $rect.End.Y
    if ($rect.Position.X -ne 0 -or $rect.End.X -ne $w -or $rect.Position.Y -ne 6 -or
        $rect.End.Y -ne $h - 6 -or $paintGap -ne $(if ($gap -lt 0) { 8 } else { 16 }) -or
        $rect.Position.Y -gt 13 -or $rect.End.Y -lt 87) { throw "事件选项边界异常 $size" }
}
Write-Host '先古之民与内嵌战斗事件接入点、焦点信号、16 组布局与语言组合及 6 组选项框边界检查通过。'

# 水晶球在事件选项之后单独打开。只读接口元数据，检查实际安装版本中的场景和次数来源。
$sphere = $game.GetType('MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere.NCrystalSphereScreen', $true)
$entity = $game.GetType('MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent.CrystalSphereMinigame', $true)
$proceed = $game.GetType('MegaCrit.Sts2.Core.Nodes.CommonUi.NProceedButton', $true)
$spherePatch = $mod.GetType('SpireSelect.Events.CrystalSpherePatch', $true)
$paint = $mod.GetType('SpireSelect.Events.CrystalSpherePaint', $true)
$source = $spherePatch.GetField('Entity', [Reflection.BindingFlags]'Static,NonPublic').GetValue($null)
if ($source.DeclaringType -ne $sphere -or $source.FieldType -ne $entity -or $source.IsStatic -or
    $entity.GetProperty('DivinationCount').PropertyType -ne [int] -or
    $entity.GetEvent('DivinationCountChanged').EventHandlerType -ne [Action]) { throw '水晶球次数接口不匹配' }
foreach ($spec in @(@('AfterReady',$sphere,'_Ready',[void]),@('Show',$proceed,'get_ShowPos',[Godot.Vector2]))) {
    $hookName,$type,$name,$result = $spec
    $hook = $spherePatch.GetMethod($hookName, [Reflection.BindingFlags]'Static,NonPublic')
    $info = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($hook)
    $method = $type.GetMethod($name, [Reflection.BindingFlags]'Instance,Public,NonPublic,DeclaredOnly')
    $params = $hook.GetParameters()
    if (!$hook.IsDefined([HarmonyLib.HarmonyPostfix],$false) -or $info.declaringType -ne $type -or
        $info.methodName -cne $name -or !$method.GetMethodBody() -or $method.GetParameters().Count -ne 0 -or
        $method.ReturnType -ne $result -or $params[0].Name -cne '__instance' -or $params[0].ParameterType -ne $type -or
        ($type -eq $sphere -and $params.Count -ne 1) -or ($type -eq $proceed -and ($params.Count -ne 2 -or
        $params[1].Name -cne '__result' -or $params[1].ParameterType -ne $result.MakeByRefType()))) {
        throw "水晶球接入点不匹配 $name"
    }
}
foreach ($total in 3,6) {
    $edge = -8
    for ($i=0; $i -lt $total; $i++) {
        $bar = $paint::Segment($i,$total)
        if ([Math]::Abs($bar.Position.X - $edge - 8) -gt .01 -or $bar.Size.Y -ne 6 -or $bar.End.Y -ne -40) {
            throw "占卜次数刻度异常 $total $i"
        }
        $edge = $bar.End.X
    }
    if ([Math]::Abs($edge - 410) -gt .01) { throw '占卜次数刻度未对齐' }
}
foreach ($word in '大幅占卜','Small Divination') {
    if ($paint::Instructions("[gold]$word[/gold]`n`n[red]![/red]") -cne "[b]$word[/b]`n`n[b]![/b]") {
        throw '占卜说明分段或强调标记错误'
    }
}
# 原版使用 1920×1080 逻辑画布，宽屏和窄屏向外扩展。另测缩小的容器。
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $view = [Godot.Vector2]::new($w,$h)
    $area = $paint::Column($view)
    $scale = $area.Size.X / 410
    $end = $paint::ProceedPosition($view) + $paint::ProceedSize
    if ($area.Position.X - 54*$scale -le $w/2 + 225 -or $area.End.X -gt $w -or $area.End.Y -gt $h -or
        $area.Position.Y - 165*$scale -lt 0 -or $end.X -ne $w-82 -or $end.Y -ne $h-80) {
        throw "水晶球操作区、快捷键或继续按钮越界 $size"
    }
    if ($w -eq 1920 -and $h -eq 1080 -and ($area.Position.X -ne 1428 -or $area.Position.Y -ne 304 -or $scale -ne 1)) {
        throw '水晶球基准布局偏离预览'
    }
}
Write-Host '水晶球接入点、3 次与 6 次刻度、双语强调及多种窗口的操作区和继续按钮边界检查通过。'
