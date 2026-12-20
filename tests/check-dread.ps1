#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$ns = 'MegaCrit.Sts2.Core.Nodes.Screens.Dread'
$dread = $game.GetType("$ns.NDreadScreen", $true)
$popup = $game.GetType("$ns.NDreadInfoDisclaimer", $true)
$hooks = $mod.GetType('SpireSelect.Selection.ScreenPatch', $true)
$dialog = $mod.GetType('SpireSelect.Selection.DreadDisclaimer', $true)
$binding = [Reflection.BindingFlags]'Static,NonPublic'
$methods = @{ OpenDread='OnSubmenuOpened'; TickDread='_Process'; CloseDread='OnSubmenuClosed' }
foreach ($key in $methods.Keys) {
    $method = $hooks.GetMethod($key, $binding)
    $hook = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($method)
    if ($hook.declaringType -ne $dread -or $hook.methodName -cne $methods[$key] -or
        $dread.GetMethod($hook.methodName).DeclaringType -ne $dread -or
        $method.GetParameters()[0].ParameterType -ne $dread) { throw "恐惧模式接入方法不匹配 $key" }
}
$hook = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($dialog)
if ($hook.declaringType -ne $popup -or $hook.methodName -cne '_Ready' -or
    $popup.GetMethod('_Ready').DeclaringType -ne $popup) { throw '规则说明接口异常' }
foreach ($field in '_rotatingCharacter','_rotatingDisplayCharacterOverride','_rotatingCharacterButton') {
    $type = if ($field -eq '_rotatingCharacterButton') { 'NCharacterSelectButton' } else { 'CharacterModel' }
    if ($dread.GetField($field,'Instance,NonPublic').FieldType.Name -ne $type) { throw "轮换接口不匹配 $field" }
}
$panel = $mod.GetType('SpireSelect.Selection.DreadPanel', $true)
$read = [HarmonyLib.PatchProcessor]::GetOriginalInstructions($panel.GetMethod('Read'))
if ('GetDreadStreak' -notin $read.operand.Name -or 'SetLocalCharacter' -in $read.operand.Name) { throw '连胜应由游戏提供' }
$rules = $mod.GetType('SpireSelect.Selection.ChallengeRules', $true)
foreach ($sample in @("[gold]介绍[/gold]`n`n[b]规则：[/b]`n[indent]1、甲`n2、[purple]乙[/purple]`n3、丙`n4、丁[/indent]`n`n[center]结语[/center]",
    "Intro`r`nRules:`r`n1. A`r`n2. B`r`n3. C`r`n4. D`r`nEnd")) {
    $result = $rules::ParseDread($sample)
    if ($result.Items.Count -ne 4 -or $result.Closing -notin '结语','End' -or $result.Heading -match '[:：]' -or
        ($result.Items -join '') -notin '甲乙丙丁','ABCD') { throw '恐惧规则正文解析错误' }
    foreach ($invalid in $sample.Replace('4','5'), "$sample`nExtra") {
        try { [void]$rules::ParseDread($invalid); throw '规则结构变化时没有回退' } catch [FormatException] { }
    }
}
$surface = $mod.GetType('SpireSelect.Selection.SelectionSurface', $true)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w, $h = $size
    $zoom = [Math]::Min($w/1920, $h/1080)
    foreach ($party in $false,$true) {
        $page = [Activator]::CreateInstance($surface, [object[]]@([float]($w/$zoom), [float]($h/$zoom), [float]$zoom, $party))
        if (!$page.Info.Encloses($page.DreadHelp) -or !$page.Info.Encloses($page.Rotation) -or
            $page.Rotation.Intersects($page.Footer) -or $page.DreadHelp.Intersects($page.Rotation) -or
            $page.Invite(4).Intersects($page.WaitingPanel)) { throw "选人布局超出范围 $size" }
    }
}
foreach ($links in 1,2,3,7,8,20,100,1000) {
    foreach ($breaking in $false,$true) {
        $chain = $surface::Chain($links,$breaking)
        $step = if ($breaking) { 85 } else { 70 }
        $half = $step * $links * $chain.Item2 / 2
        if ($chain.Item1 - $half -lt 86 -or $chain.Item1 + $half -gt 636 -or $chain.Item2 -gt 1) { throw '锁链越界' }
    }
}
$resume = $mod.GetType('SpireSelect.Modes.ResumeView', $true)
$runType = $game.GetType('MegaCrit.Sts2.Core.Saves.SerializableRun',$true)
$run = [Activator]::CreateInstance($runType)
$run.Players = [Activator]::CreateInstance($runType.GetProperty('Players').PropertyType)
$run.GameMode = 'Dread'
$run.CurrentActIndex = 1
$coord = $run.VisitedMapCoords.GetType().GenericTypeArguments[0]
foreach ($floor in 1..7) { $run.VisitedMapCoords.Add([Activator]::CreateInstance($coord,@(0,$floor))) }
$progress = $resume::Progress($run,10)
if ($progress.Item1 -cne '2' -or $progress.Item2 -cne '7' -or $progress.Item3 -cne '10') { throw '恐惧读档进度错误' }
$run.Players.Add([Activator]::CreateInstance($run.Players.GetType().GenericTypeArguments[0]))
$run.IsCustomGame = $true
if ($resume::Supports($run,$true)) { throw '误接入自定模式' }
$run.IsCustomGame = $false
$run.DailyTime = [DateTimeOffset]::UnixEpoch
if ($resume::Supports($run,$false)) { throw '误接入每日挑战' }
$history = $mod.GetType('SpireSelect.Modes.HistoryData',$true)
$fields = [HarmonyLib.PatchProcessor]::GetOriginalInstructions($history.GetConstructors()[0]).operand
foreach ($key in '%AscensionIconDread','%AscensionIconDreadLoss','%AscensionLabel') {
    if ($key -notin $fields) { throw "历史记录缺少原生标识 $key" }
}
Write-Output '恐惧模式选人、轮换、连胜链、双语说明、多种尺寸布局、多人读档与历史记录接口检查通过'
