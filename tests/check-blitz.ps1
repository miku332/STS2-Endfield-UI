#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$ns = 'MegaCrit.Sts2.Core.Nodes.Screens'
$blitz = $game.GetType("$ns.Blitz.NBlitzScreen",$true)
$standard = $game.GetType("$ns.CharacterSelect.NCharacterSelectScreen",$true)
$popup = $game.GetType("$ns.Blitz.NBlitzInfoDisclaimer",$true)
$patch = $mod.GetType('SpireSelect.Selection.ScreenPatch',$true)
$dialog = $mod.GetType('SpireSelect.Selection.BlitzDisclaimer',$true)
$modalHook = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($dialog)
if ($modalHook.declaringType -ne $popup -or $modalHook.methodName -cne '_Ready' -or
    $popup.GetMethod('_Ready').DeclaringType -ne $popup -or
    !$blitz.GetMethod('InitializeMultiplayerAsHost') -or !$blitz.GetMethod('InitializeMultiplayerAsClient') -or
    $blitz.GetProperty('Lobby').PropertyType.Name -ne 'StartRunLobby' -or
    $blitz.GetField('_charButtonContainer','Instance,NonPublic').FieldType -ne [Godot.Control]) {
    throw '极速选人或说明弹窗接口不匹配'
}
$methods = @{Open='OnSubmenuOpened'; Tick='_Process'; Close='OnSubmenuClosed'}
foreach ($mode in 'Blitz','Standard') {
    $target = if ($mode -eq 'Blitz') { $blitz } else { $standard }
    foreach ($key in $methods.Keys) {
        $method = $patch.GetMethod("$key$mode",[Reflection.BindingFlags]'Static,NonPublic')
        $hook = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($method)
        if ($hook.declaringType -ne $target -or $hook.methodName -cne $methods[$key] -or
            $target.GetMethod($hook.methodName).DeclaringType -ne $target -or
            $method.GetParameters()[0].ParameterType -ne $target) { throw "选人补丁目标错误 $key$mode" }
    }
}
$net = $game.GetType('MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType',$true)
foreach ($kind in [Enum]::GetValues($net)) {
    if ($patch::SupportsChallenge($kind) -ne ($kind.ToString() -cin 'Singleplayer','Host','Client')) { throw "极速模式范围错误 $kind" }
}
foreach ($hook in $patch.GetMethod('OpenBlitz',[Reflection.BindingFlags]'Static,NonPublic'), $dialog.GetMethod('Show',[Reflection.BindingFlags]'Static,NonPublic')) {
    if ([HarmonyLib.PatchProcessor]::GetOriginalInstructions($hook).operand -notcontains $patch.GetMethod('SupportsChallenge')) {
        throw "缺少极速大厅类型检查 $hook"
    }
}
$selection = $mod.GetType('SpireSelect.Selection.SelectionView',$true)
$ascension = $selection.GetMethod('Ascension',[Reflection.BindingFlags]'Instance,NonPublic')
if ([HarmonyLib.PatchProcessor]::GetOriginalInstructions($ascension).operand -contains '00') {
    throw '进阶等级应与标准模式一致，个位数不补零'
}
$rules = $mod.GetType('SpireSelect.Selection.ChallengeRules',$true)
foreach ($sample in @("介绍`n`n[b]规则：[/b]`n[indent]1、甲`n2、[blue]7[/blue]场`n3、丙`n4、丁`n5、戊[/indent]",
    "Intro`r`n`r`nRules:`r`n1. A`r`n2. B 7`r`n3. C`r`n4. D`r`n5. E")) {
    $parsed = $rules::Parse($sample)
    if ($parsed.Items.Count -ne 5 -or $parsed.Encounters -ne '7' -or $parsed.Heading -match '[:：]' -or
        ($parsed.Items -join '') -match '[\[\]、.]') { throw '规则编号、富文本或遭遇数解析异常' }
    foreach ($bad in $sample.Replace('7',''), $sample.Replace('5','6'), "$sample`nextra") {
        try { [void]$rules::Parse($bad); throw '不支持的文本未回退' } catch [FormatException] { }
    }
}
# 只用内存里的模拟存档，验证共用读档入口和原版的本阶段楼层口径。
$resumeView = $mod.GetType('SpireSelect.Modes.ResumeView',$true)
$resumeLayout = $mod.GetType('SpireSelect.Modes.ResumeLayout',$true)
$modeLayout = $mod.GetType('SpireSelect.Modes.ModeLayout',$true)
$runType = $game.GetType('MegaCrit.Sts2.Core.Saves.SerializableRun',$true)
$run = [Activator]::CreateInstance($runType)
$run.Players = [Activator]::CreateInstance($runType.GetProperty('Players').PropertyType)
$factory = [HarmonyLib.PatchProcessor]::GetOriginalInstructions($resumeView.GetMethod('Create'))
$mount = $resumeView.GetMethod('Mount',[Reflection.BindingFlags]'NonPublic,Instance')
if ($factory.operand -notcontains $resumeView.GetMethod('Supports') -or
    [HarmonyLib.PatchProcessor]::GetOriginalInstructions($mount).operand -notcontains '%BlitzPlaceholder') {
    throw '缺少读档模式检查或未处理原版极速标题'
}
foreach ($count in 0..5) {
    if ($count) { $run.Players.Add([Activator]::CreateInstance($run.Players.GetType().GenericTypeArguments[0])) }
    foreach ($mode in 'Standard','Blitz','Dread','Daily','None') {
        $run.GameMode = $mode
        $expected = $mode -in 'Standard','Blitz','Dread' -and $count -in 1..4
        if ($resumeView::Supports($run,$false) -ne $expected -or $resumeView::Supports($run,$true) -ne ($expected -and $mode -eq 'Dread')) {
            throw "读档模式、人数或轮换角色检查失败 $mode / $count"
        }
    }
}
$run.Players.RemoveAt(4)
$run.GameMode = 'Blitz'
$run.DailyTime = [DateTimeOffset]::UnixEpoch
if ($resumeView::Supports($run,$false)) { throw '误接入有每日挑战日期的存档' }
$run.DailyTime = $null
$run.IsCustomGame = $true
if ($resumeView::Supports($run,$false)) { throw '误接入自定极速存档' }
$hint = $mod.GetType('SpireSelect.Modes.CustomLoadHint',$true)
$copy = [Activator]::CreateInstance($runType)
$copy.Players = $run.Players
$copy.GameMode = 'Blitz'
$hint::Remember($run,$copy)
if ($resumeView::Supports($copy,$false) -or $copy.IsCustomGame) { throw '房主重建的自定极速存档识别错误' }
$run.IsCustomGame = $false
$idType = $game.GetType('MegaCrit.Sts2.Core.Models.ModelId',$true)
$known = [Array]::CreateInstance($idType,1)
$known[0] = $idType::Deserialize('MODIFIER.HOARDER')
$modifier = [Activator]::CreateInstance($run.Modifiers.GetType().GenericTypeArguments[0])
$modifier.Id = $known[0]
$run.Modifiers.Add($modifier)
if (!$hint::HasCustomRules($run,$known) -or $hint::Matches($run,$known)) { throw '队员的自定极速特效识别错误' }
$run.Modifiers.Clear()
if (!$resumeView::Supports($run,$false)) { throw '自定标记影响了其他极速存档' }
$run.CurrentActIndex = 1
$coord = $run.VisitedMapCoords.GetType().GenericTypeArguments[0]
foreach ($floor in 0..12) {
    if ($floor) { $run.VisitedMapCoords.Add([Activator]::CreateInstance($coord,@(0,$floor))) }
    $progress = $resumeView::Progress($run,3)
    if ($progress.Item1 -cne '2' -or $progress.Item2 -cne "$floor" -or $progress.Item3 -cne '3') {
        throw "极速阶段、楼层或进阶数值错误 $floor"
    }
}
$run.GameMode = 'Standard'
$run.VisitedMapCoords.Clear()
$progress = $resumeView::Progress($run,3)
if ($progress.Item1 -cne '02' -or $progress.Item2 -cne '00' -or $progress.Item3 -cne '03') {
    throw '标准多人读档数字格式被改动'
}
$layout = $mod.GetType('SpireSelect.Selection.ChallengeLayout',$true)
$surface = $mod.GetType('SpireSelect.Selection.SelectionSurface',$true)
$image = [Godot.Vector2]::new(728,830)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w, $h = $size
    $menu = [Activator]::CreateInstance($modeLayout,[object[]]@([float]$w,[float]$h,4))
    $resume = [Activator]::CreateInstance($resumeLayout,[object[]]@($menu))
    if (!$resume.BlitzHealth.Position.IsEqualApprox($resume.Stats.Position) -or
        $resume.BlitzHealth.Size.X -ne 282 -or $resume.BlitzAct.Size.X -ne 188 -or $resume.BlitzFloor.Size.X -ne 204 -or
        [Math]::Abs($resume.BlitzHealth.End.X - $resume.BlitzAct.Position.X) -gt .01 -or
        [Math]::Abs($resume.BlitzAct.End.X - $resume.BlitzFloor.Position.X) -gt .01 -or
        !$resume.BlitzFloor.End.IsEqualApprox($resume.Stats.End) -or $resume.BlitzFloor.Intersects($resume.Art)) {
        throw "极速读档生命、阶段与楼层布局错误 $size"
    }
    foreach ($id in 'IRONCLAD','SILENT','DEFECT','NECROBINDER','REGENT','FOOL') {
        $height = if ($id -eq 'IRONCLAD') { 980 } else { 895 }
        $crop = $resume.BlitzOrigin.Y + $height * $resumeLayout::BlitzScale($id)
        if ([Math]::Abs($crop - $menu.Page.BarTop) -gt .01 -or $resume.Art.End.Y -ne $menu.Page.BarTop) {
            throw "极速读档立绘与底栏不齐 $size / $id"
        }
    }
    $viewport = [Godot.Vector2]::new($w,$h)
    $result = [Activator]::CreateInstance($layout,[object[]]@($viewport,$image))
    $z = $result.Zoom
    $page = [Activator]::CreateInstance($surface,[object[]]@([float]($w/$z),[float]($h/$z),$z))
    $party = [Activator]::CreateInstance($surface,[object[]]@([float]($w/$z),[float]($h/$z),$z,$true))
    if (!$party.Info.Encloses($party.BlitzHelp) -or $party.BlitzHelp.Position.X -lt 450 -or
        $party.BlitzHelp.End.Y -ge (($h/$z-1080)/2 + 149) -or
        $party.PartyPortraitX + 498 * $party.PartyPortraitScale -ge $party.PartyHeader.Position.X -or
        $party.WaitingPanel.Position.X -ne $party.PartyHeader.Position.X -or
        $party.WaitingPanel.End.Y -ge $party.FooterTop -or !$party.Footer.Encloses($party.PartyAction) -or
        [Math]::Abs($party.PartyAction.End.X - $party.PartyHeader.End.X) -gt .01) {
        throw "极速说明、队伍、等待提示或准备按钮位置异常 $size"
    }
    $canvas = [Godot.Transform2D]::new([Godot.Vector2]::new($z,0),[Godot.Vector2]::new(0,$z),[Godot.Vector2]::new(20,-20))
    foreach ($count in 1..4) {
        $row = $party.PartyRow($count-1)
        $invite = $party.Invite($count)
        $parent = [Godot.Transform2D]::new(0,[Godot.Vector2]::new(56,25+60*$count))
        $hit = $party.InviteBounds($count,$parent,$canvas)
        if ([Math]::Abs($row.End.Y - $party.PartyHeader.End.Y - 84*$count) -gt .01 -or
            [Math]::Abs($invite.Position.Y - $row.End.Y - 18) -gt .01 -or
            $invite.End.Y -ge $party.WaitingPanel.Position.Y -or
            !($parent * $hit).IsEqualApprox($canvas * $invite)) {
            throw "极速队伍、邀请按钮或点击范围错位 $size / $count"
        }
    }
    $paper, $button = $result.PaperBounds, $result.ButtonBounds
    if (!$paper.GetCenter().IsEqualApprox($image / 2.0) -or $paper.Size.X -gt $w -or $paper.Size.Y -gt $h -or
        !$paper.Encloses($button) -or $page.BlitzHelp.End.X * $z -gt $w -or $page.BlitzHelp.Position.Y -lt 0 -or
        $page.BlitzHelp.Intersects($page.Info) -or $page.BlitzHelp.Intersects($page.Footer) -or
        !($button.Position - $paper.Position).IsEqualApprox($layout::Confirm.Position * $z) -or
        !$button.Size.IsEqualApprox($layout::Confirm.Size * $z)) { throw "说明或点击区域越界 $size" }
}
if (!$layout::Footer.Encloses($layout::Confirm) -or $layout::Row(4).End.Y -gt $layout::Footer.Position.Y) {
    throw '规则行与底栏重叠或确认按钮溢出'
}
Write-Output '单人和多人极速选人、多人极速读档接入、属性与立绘布局、模式隔离、规则解析、多种尺寸的弹窗与 1 至 4 人队伍布局检查通过'
