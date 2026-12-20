#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$view = $mod.GetType('SpireSelect.Modes.CustomView',$true)
$page = $mod.GetType('SpireSelect.Modes.CustomLayout',$true)
$layout = $mod.GetType('SpireSelect.Modes.ModeLayout',$true)
$ns = 'MegaCrit.Sts2.Core.Nodes.Screens'
$screen = $game.GetType("$ns.CustomRun.NCustomRunScreen",$true)
$stack = $game.GetType("$ns.MainMenu.NSubmenuStack",$true)
$patch = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($mod.GetType('SpireSelect.Modes.ModePatch',$true))
$check = $game.GetType("$ns.CustomRun.NRunModifierTickbox",$true)
$mode = $game.GetType("$ns.CustomRun.NCustomGameModeDropdown",$true)
$load = $game.GetType("$ns.CustomRun.NCustomRunLoadScreen",$true)
# BaseLib wraps the original row in a clipping scroll container after five characters.
# Inspect the binding without starting Godot or requiring BaseLib as a dependency.
$ctor = $view.GetConstructor([type[]]@($screen,[bool]))
$binding = [HarmonyLib.PatchProcessor]::GetOriginalInstructions($ctor)
if ($binding.operand -contains 'LeftContainer/CharSelectButtons/ButtonContainer' -or
    $binding.operand -notcontains '_charButtonContainer' -or
    $screen.GetField('_charButtonContainer','Instance,NonPublic').FieldType -ne [Godot.Control]) {
    throw '自定模式必须使用游戏持有的角色按钮容器，兼容额外滚动层'
}
if ($patch.declaringType -ne $stack -or $patch.methodName -cne 'Push' -or
    !$screen.IsSubclassOf($stack.GetMethod('Push').GetParameters()[0].ParameterType) -or
    !$view.GetConstructor([type[]]@($screen,[bool])) -or $view.GetConstructor([type[]]@($load,[bool])) -or
    $screen.GetProperty('Lobby').PropertyType.Name -ne 'StartRunLobby' -or !$screen.GetMethod('InitializeSingleplayer') -or
    $check.GetProperty('Modifier').PropertyType.Name -ne 'ModifierModel' -or
    $check.GetProperty('IsTicked').PropertyType -ne [bool] -or $mode.GetProperty('SelectedGameMode').PropertyType.Name -ne 'GameMode') {
    throw '自定模式接入接口不匹配'
}
$net = $game.GetType('MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType',$true)
foreach ($kind in [Enum]::GetValues($net)) {
    if ($view::Supports($kind) -ne ($kind.ToString() -cin 'Singleplayer','Host','Client')) { throw "误接入 $kind" }
}
$party = $view.GetNestedType('CustomParty','NonPublic')
$client = $game.GetType('MegaCrit.Sts2.Core.Multiplayer.NetClientGameService',$true)
if (!$screen.GetMethod('InitializeMultiplayerAsHost') -or !$screen.GetMethod('InitializeMultiplayerAsClient') -or
    $client.GetProperty('HostNetId').PropertyType -ne [uint64] -or
    $party.GetProperty('Invite').PropertyType.Name -ne 'NInvitePlayersButton' -or
    $party.GetProperty('Unready').PropertyType.Name -ne 'NBackButton') { throw '多人自定模式大厅接口变化' }
$saved = $mod.GetType('SpireSelect.Modes.CustomLoadView',$true)
$loadCtor = $saved.GetConstructor([type[]]@($load,[bool]))
$open = $mod.GetType('SpireSelect.Modes.ModePatch',$true).GetMethod('Open',[Reflection.BindingFlags]'Static,NonPublic')
$routes = [HarmonyLib.PatchProcessor]::GetOriginalInstructions($open)
if (!$loadCtor -or $routes.operand -notcontains $loadCtor -or $routes.operand -notcontains $ctor -or
    !$load.GetMethod('InitializeAsHost') -or !$load.GetMethod('InitializeAsClient') -or
    $load.GetField('_lobby','Instance,NonPublic').FieldType.Name -ne 'LoadRunLobby' -or
    [HarmonyLib.PatchProcessor]::GetOriginalInstructions($loadCtor).operand -notcontains '_lobby') {
    throw '多人自定读档的接入入口或存档大厅不匹配'
}
# The game may push the ordinary resume screen after dropping IsCustomGame.
# Exercise the UI-only hint on separate save objects, including a remote copy.
$hint = $mod.GetType('SpireSelect.Modes.CustomLoadHint',$true)
$manager = $game.GetType('MegaCrit.Sts2.Core.Runs.RunManager',$true)
$runType = $game.GetType('MegaCrit.Sts2.Core.Saves.SerializableRun',$true)
$hintPatch = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($hint)
$resumeFactory = $mod.GetType('SpireSelect.Modes.ResumeView',$true).GetMethod('Create')
$factoryCalls = [HarmonyLib.PatchProcessor]::GetOriginalInstructions($resumeFactory).operand
if ($hintPatch.declaringType -ne $manager -or $hintPatch.methodName -cne 'CanonicalizeSave' -or
    $manager.GetMethod('CanonicalizeSave',[type[]]@($runType,[uint64])).ReturnType -ne $runType -or
    $routes.operand -notcontains $resumeFactory -or $factoryCalls -notcontains $hint.GetMethod('Matches') -or
    $factoryCalls -notcontains $saved.GetConstructor([type[]]@($stack.GetMethod('Push').GetParameters()[0].ParameterType,
        $game.GetType('MegaCrit.Sts2.Core.Multiplayer.Game.Lobby.LoadRunLobby'),[bool]))) {
    throw '普通多人读档入口未连接自定布局或存档标记'
}
$source = [Activator]::CreateInstance($runType)
$rebuilt = [Activator]::CreateInstance($runType)
$remote = [Activator]::CreateInstance($runType)
$regular = [Activator]::CreateInstance($runType)
foreach ($run in $source,$rebuilt,$remote,$regular) { $run.GameMode = 'Standard' }
$source.IsCustomGame = $true
$hint::Remember($source,$rebuilt)
$hint::Remember($regular,$regular)
if (!$hint::Matches($source) -or !$hint::Matches($rebuilt) -or $hint::Matches($regular) -or
    $hint::Matches($remote) -or $rebuilt.IsCustomGame -or !$source.IsCustomGame) {
    throw '无特效自定存档识别失败、串档或改写了存档标记'
}
$idType = $game.GetType('MegaCrit.Sts2.Core.Models.ModelId',$true)
$known = [Array]::CreateInstance($idType,4)
foreach ($entry in 'HOARDER','SPECIALIZED','INSANITY','ALL_STAR') {
    $modifier = [Activator]::CreateInstance($remote.Modifiers.GetType().GenericTypeArguments[0])
    $modifier.Id = $idType::Deserialize("MODIFIER.$entry")
    $known[$remote.Modifiers.Count] = $idType::Deserialize("MODIFIER.$entry")
    $remote.Modifiers.Add($modifier)
}
if (!$hint::Matches($remote,$known) -or $remote.IsCustomGame -or $remote.Modifiers.Count -ne 4) {
    throw '同步的四特效自定存档识别失败'
}
foreach ($other in 'Daily','Blitz','Dread','None') {
    $remote.GameMode = $other
    if ($hint::Matches($remote,$known)) { throw "误接入其他模式 $other" }
}
$remote.GameMode = 'Standard'
$remote.DailyTime = [DateTimeOffset]::UnixEpoch
if ($hint::Matches($remote,$known)) { throw '误接入每日挑战' }
$remote.DailyTime = $null
$remote.Modifiers.Clear()
$modifier.Id = $idType::Deserialize('MODIFIER.UNKNOWN_EXTRA')
$remote.Modifiers.Add($modifier)
if ($hint::Matches($remote,$known)) { throw '仅有未知特效的普通存档被误识别为自定模式' }
if ($saved::Duration(0) -cne '00:00:00' -or $saved::Duration(2536) -cne '00:42:16' -or
    $saved::Duration(90061) -cne '25:01:01') { throw '读档时长显示异常' }
foreach ($active in 0,1,3,8,20,21) {
    $height = 0
    for ($i=0; $i -lt 21; $i++) {
        $height += $page::SavedRowHeight($i,$active)
        if ($active -eq 3 -and $i -eq 6 -and $height -ne 800) { throw '读档首屏特效布局偏离确认稿' }
    }
    $divider = if ($active -lt 21) { 62 } else { 0 }
    if ($height -ne 110*$active + 102*(21-$active) + $divider) { throw "读档特效组间距异常 $active" }
}
foreach ($count in 0,1,3,7,8,9,19,21,70) {
    $icons = $page::SummaryIcons($count)
    if ($icons -ne $(if ($count -gt 8) { 7 } else { $count }) -or
        1838 - $icons * 58 - 206 - $(if ($count -gt $icons) { 54 } else { 0 }) -le 1160) { throw "特效汇总超出标题区 $count" }
}
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $layoutValue = [Activator]::CreateInstance($layout,[object[]]@([float]$size[0],[float]$size[1],21))
    $p = [Activator]::CreateInstance($page,[object[]]@($layoutValue))
    $bounds = [Godot.Rect2]::new(0,0,$layoutValue.Page.Width,$layoutValue.Page.Height)
    $controls = @($layoutValue.Back, $p.Start, $p.Random, $p.Stage, $p.Mode, $p.Seed, $p.Arrow($false), $p.Arrow($true), $p.List)
    if (!$bounds.Encloses($p.Unready) -or !$p.Unready.Position.IsEqualApprox($layoutValue.Back.Position) -or
        $p.Unready.Intersects($p.Stage) -or $p.Unready.Intersects($p.Random)) { throw "取消准备位置异常 $size" }
    foreach ($members in 1..4) {
        foreach ($invite in $true,$false) {
            $blocks = @($p.Portrait, $p.PartyHeader)
            if ($invite) { $blocks += $p.Invite }
            for ($i = 0; $i -lt $members; $i++) {
                $row = $p.Member($i,$members,$invite)
                if ($row.Size.Y -lt 56 -or $row.Size.X -lt 380) { throw "队员行空间不足 $size / $members" }
                $blocks += $row
            }
            for ($i = 0; $i -lt $blocks.Count; $i++) {
                if (!$p.Stage.Encloses($blocks[$i])) { throw "多人区域越界 $size / $members" }
                for ($j = 0; $j -lt $i; $j++) {
                    if ($blocks[$j].Intersects($blocks[$i])) { throw "队伍、邀请或立绘重叠 $size / $members" }
                }
            }
        }
    }
    foreach ($count in 1,5,6,8,10) {
        $areas = $controls + @(for ($i=0; $i -lt $count; $i++) { $p.Hero($i,$count) })
        for ($i=0; $i -lt $areas.Count; $i++) {
            $box = $areas[$i]
            if (!$box.HasArea() -or !$bounds.Encloses($box)) { throw "控件越界 $size / $box" }
            for ($j=0; $j -lt $i; $j++) {
                if ($box.Intersects($areas[$j])) { throw "点击区域重叠 $size / $i $j" }
            }
        }
    }
    $dropdown = [Godot.Rect2]::new($p.Mode.Position.X, $p.Mode.Position.Y - 3*64, 335, 3*64)
    if ($dropdown.Intersects($p.Seed) -or $dropdown.Intersects($p.List) -or !$bounds.Encloses($dropdown)) {
        throw "展开菜单越界 $size"
    }
    if ($p.List.Size.Y -ne 8 * $page::RowHeight -or !$p.Level.Encloses($p.Arrow($true)) -or
        !$p.Level.Encloses($p.Arrow($false)) -or $p.Thumb(800,0).HasArea()) { throw "特效或进阶行异常 $size" }
    # Reproduce a VBox retaining an extra screen of height after the rows shrink.
    $scale = $layoutValue.Page.Scale
    $viewport = $p.List.Size.Y * $scale
    foreach ($count in 1,8,9,21,62,240) {
        foreach ($active in -1,3) {
            $bottom = 0
            for ($i=0; $i -lt $count; $i++) {
                $row = if ($active -lt 0) { $page::RowHeight } else { $page::SavedRowHeight($i,$active) }
                $bottom += $row * $scale
            }
            foreach ($container in $bottom,($bottom + 1.5*$viewport)) {
                $padding = $page::BottomPadding($container,$bottom,$viewport)
                # NScrollableContainer maps a 100% drag to this native position.
                $limit = $viewport - ($container + $padding)
                $expected = [math]::Min(0.0, $viewport - $bottom)
                if ([math]::Abs($limit - $expected) -gt .01) { throw "原生滑条行程异常 $size / $count / $active" }
                foreach ($fraction in 0,.5,1,2,.5,0) {
                    $y = $page::ScrollY($limit*$fraction,$bottom,$viewport)
                    if ([math]::Abs($y - $expected*[math]::Min(1.0,[double]$fraction)) -gt .01 -or
                        $bottom + $y -le 0) { throw "特效滚动越界 $size / $count / $active / $fraction" }
                }
                if ($page::ScrollY(100,$bottom,$viewport) -ne 0 -or
                    [math]::Abs($page::ScrollY(-$container-$viewport,$bottom,$viewport) - $expected) -gt .01) {
                    throw "快速拖动后未停在首尾 $size / $count / $active"
                }
            }
        }
    }
    foreach ($count in 9,21,62,240) {
        $height = $count * $page::RowHeight
        $end = $height - $p.List.Size.Y
        $first = $p.Thumb($height,0)
        $last = $p.Thumb($height,$end)
        if (!$first.IsEqualApprox($p.Thumb($height,-30)) -or !$last.IsEqualApprox($p.Thumb($height,$end+50)) -or
            !$p.Track.Encloses($first) -or !$p.Track.Encloses($last) -or $first.Position.Y -ge $last.Position.Y -or
            [math]::Abs($last.End.Y - $p.List.End.Y + 10) -gt .01) { throw "滚动条首尾或回弹越界 $count" }
    }
    if ($size[0] -eq 1920 -and $size[1] -eq 1080 -and (!$p.List.IsEqualApprox([Godot.Rect2]::new(910,128,928,800)) -or
        !$p.Start.IsEqualApprox([Godot.Rect2]::new(1548,992,290,72)) -or
        !$p.Hero(5,6).End.IsEqualApprox([Godot.Vector2]::new(842,639)))) { throw '偏离确认稿' }
    Write-Output "通过 $size / 单人及多人自定模式选人、队伍、邀请、特效滚动和操作区域"
}
