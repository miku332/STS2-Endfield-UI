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
$daily = $game.GetType("$ns.DailyRun.NDailyRunScreen",$true)
$view = $mod.GetType('SpireSelect.Modes.DailyView',$true)
$boardLayer = $mod.GetType('SpireSelect.Modes.DailyLeaderboardLayer',$true)
$loadView = $game.GetType("$ns.DailyRun.NDailyRunLoadScreen",$true)
$gameOver = $game.GetType("$ns.GameOverScreen.NGameOverScreen",$true)
$modeStack = $game.GetType("$ns.MainMenu.NSubmenuStack",$true)
$modePatch = $mod.GetType('SpireSelect.Modes.ModePatch',$true)
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
$party = $game.GetType('MegaCrit.Sts2.Core.Multiplayer.Game.Lobby.StartRunLobby',$true)
$member = $game.GetType('MegaCrit.Sts2.Core.Entities.Multiplayer.StartRunLobbyPlayer',$true)
$invite = $game.GetType('MegaCrit.Sts2.Core.Nodes.Multiplayer.NInvitePlayersButton',$true)
if ($view.GetField('invite',$flags).FieldType -ne $invite -or
    !$invite.GetMethod('Initialize',[type[]]@($party)) -or
    $party.GetProperty('LocalPlayer').PropertyType -ne $member -or
    $party.GetProperty('Players').PropertyType.GetGenericArguments()[0] -ne $member -or
    $member.GetField('id').FieldType -ne [uint64] -or $member.GetField('isReady').FieldType -ne [bool] -or
    $member.GetField('character').FieldType.Name -ne 'CharacterModel') { throw '每日挑战联机队伍或邀请接口不匹配' }
if (!$view.GetConstructor([type[]]@($loadView,[bool])) -or
    $loadView.GetField('_lobby',$flags).FieldType.Name -ne 'LoadRunLobby' -or
    !$loadView.GetMethod('InitializeAsHost') -or !$loadView.GetMethod('InitializeAsClient') -or
    !$boardLayer.GetMethod('Attach',[Reflection.BindingFlags]'Public,Static',$null,[type[]]@([Godot.Control],$game.GetType("$ns.DailyRun.NDailyRunLeaderboard",$true),[bool]),$null) -or
    !$loadView.IsSubclassOf($game.GetType("$ns.MainMenu.NSubmenu",$true)) -or !$modePatch.GetMethod('Open',[Reflection.BindingFlags]'NonPublic,Static') -or
    !$gameOver.GetMethod('_Ready') -or !$modeStack.GetMethod('Push') -or
    !$gameOver.GetMethod('OpenSummaryScreen',[Reflection.BindingFlags]'NonPublic,Instance') -or !$view.GetConstructor([type[]]@($daily,[bool])) -or !$daily.IsSubclassOf($game.GetType("$ns.MainMenu.NSubmenu",$true)) -or
    $daily.GetField('_lobby',$flags).FieldType.Name -ne 'StartRunLobby' -or !$daily.GetField('dateFormat') -or
    !$daily.GetMethod('InitializeSingleplayer') -or !$daily.GetMethod('InitializeMultiplayerAsHost') -or
    !$daily.GetMethod('InitializeMultiplayerAsClient')) { throw '每日挑战入口、加载页或排行榜复用接口不匹配' }
# A saved teammate must keep the same row while disconnecting, reconnecting and toggling ready.
$savedMember = $mod.GetType('SpireSelect.Modes.PartyMember',$true)
$loadPlayer = $game.GetType('MegaCrit.Sts2.Core.Entities.Multiplayer.LoadRunLobbyPlayer',$true)
$parameters = $savedMember.GetMethod('RefreshSaved').GetParameters()
$roster = [Activator]::CreateInstance($parameters[0].ParameterType)
$online = [Activator]::CreateInstance($parameters[1].ParameterType)
foreach ($id in 1,2) {
    $roster.Add([Activator]::CreateInstance($savedMember,@([uint64]$id,"Player $id",$null,$false,$false)))
    $player = [Activator]::CreateInstance($loadPlayer)
    $player.id = $id
    $player.isReady = $true
    $online.Insert(0,$player)
}
function Assert-SavedParty([int]$count,[bool]$ready) {
    if ($savedMember::RefreshSaved($roster,$online) -ne $count -or $roster.Count -ne 2 -or
        !$roster[0].Connected -or !$roster[0].Ready -or $roster[1].Id -ne 2 -or
        $roster[1].Connected -ne ($count -eq 2) -or $roster[1].Ready -ne $ready) {
        throw '读档队伍连接人数或准备状态异常'
    }
}
Assert-SavedParty 2 $true
$online.RemoveAt(0)
Assert-SavedParty 1 $false
$online.Add($player)
Assert-SavedParty 2 $true
$player.isReady = $false
$online[1] = $player
Assert-SavedParty 2 $false
$row = $game.GetType("$ns.DailyRun.NDailyRunLeaderboardRow",$true)
$board = $game.GetType("$ns.DailyRun.NDailyRunLeaderboard",$true)
$loadBoard = $loadView.GetField('_leaderboard',$flags)
$resultBoard = $gameOver.GetField('_leaderboard',$flags)
if (!$loadBoard -or $loadBoard.FieldType -ne $board -or !$resultBoard -or $resultBoard.FieldType -ne $board -or
    $row.GetField('_isYou',$flags).FieldType -ne [bool] -or !$board.GetMethod('SetDay') -or
    $board.GetField('_maxEntries',[Reflection.BindingFlags]'NonPublic,Static').GetRawConstantValue() -ne 10) {
    throw '排行榜字段或单页容量不匹配'
}
$mode = $mod.GetType('SpireSelect.Modes.ModeLayout',$true)
$dailyLayout = $mod.GetType('SpireSelect.Modes.DailyLayout',$true)
$results = $mod.GetType('SpireSelect.Modes.DailyResultLayout',$true)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $menu = [Activator]::CreateInstance($mode,[object[]]@([float]$w,[float]$h,3))
    $page = [Activator]::CreateInstance($dailyLayout,[object[]]@($menu))
    # 结算榜单与开局榜单布局不同，末行、页码和翻页按钮均须落在底板内。
    $end = [Activator]::CreateInstance($results,@($menu.Page))
    $panel = $end.Board
    if ($panel.Position.X -lt 0 -or $panel.End.X -gt $menu.Page.Width -or $panel.Position.Y -lt 0 -or
        $panel.End.Y -gt $menu.Page.BarTop -or !$panel.Encloses($end.Global) -or !$panel.Encloses($end.Day) -or
        $end.Day.End.X -gt $end.Global.Position.X -or $end.Day.End.Y -gt $end.Table.Position.Y -or
        $end.PageArrow($true).Position.X - $end.PageArrow($false).End.X -lt 136) { throw "结算榜单越界 $size" }
    $last = $end.Table.End.Y
    foreach ($index in 0..9) {
        $entry = $end.Row($index)
        if (!$panel.Encloses($entry) -or $entry.Position.Y -lt $last -or $end.NameSize -lt 18 -or
            2 * $end.NameSize -gt $entry.Size.Y) { throw "结算榜单玩家名或行距异常 $size / $index" }
        $last = $entry.End.Y
    }
    foreach ($next in $false,$true) {
        $arrow = $end.PageArrow($next)
        if (!$panel.Encloses($arrow) -or $last -gt $arrow.Position.Y -or !$end.Day.Encloses($end.DayArrow($next))) {
            throw "结算榜单翻页按钮越界 $size"
        }
    }
    if (!$page.Stage.Encloses($page.Portrait) -or !$page.Stage.Encloses($page.Team) -or
        $page.Stage.End.X -ge $page.Table.Position.X -or $page.Day.End.X -ge $page.Global.Position.X -or
        $page.Global.End.Y -ge $page.Table.Position.Y -or $page.Effect(2).End.Y -ge $menu.Page.BarTop -or
        $page.Stage.End.Y -ge $page.Effect(0).Position.Y) { throw "挑战内容越界 $size" }
    if ($page.Portrait.Position.X -ne $page.Stage.Position.X -or $page.Portrait.End.X -ne $page.Stage.End.X) {
        throw "立绘在角色横幅内部被裁切 $size"
    }
    $origin = $page.Portrait.Position + $page.PortraitOrigin
    if ([Math]::Abs($origin.X - $menu.Left - 696) -gt .01 -or [Math]::Abs($origin.Y - $page.Stage.Position.Y) -gt .01 -or
        [Math]::Abs($page.PortraitCenter.X - $origin.X) -gt .01) { throw "角色或背景圆环偏移 $size" }
    $bottom = $page.Table.End.Y
    foreach ($index in 0..9) {
        $entry = $page.Row($index)
        if ([Math]::Abs($entry.Position.Y-$bottom) -gt .01 -or $entry.End.X -ne $page.Table.End.X) { throw "榜单错位 $size / $index" }
        $bottom = $entry.End.Y
    }
    $targets = @($page.DayArrow($false),$page.DayArrow($true),$page.Global,$page.PageArrow($false),$page.PageArrow($true),$page.Unready,$page.Start,$page.Warning)
    foreach ($count in 1..4) {
        foreach ($canInvite in @($true,$false)) {
            $previous = $page.PartyHeader
            if (!$page.Team.Encloses($previous)) { throw "队伍标题越界 $size" }
            for ($i = 0; $i -lt $count; $i++) {
                $slot = $page.Member($i,$count,$canInvite)
                if (!$page.Team.Encloses($slot) -or $slot.Size.Y -lt 56 -or
                    [Math]::Abs($slot.Position.Y - $previous.End.Y) -gt .01) {
                    throw "队伍成员错位 $size / $count 人 / $i"
                }
                $previous = $slot
            }
            if (!$canInvite) { continue }
            $button = $page.Invite($count)
            $hit = $menu.Page.ButtonBounds($button,[Godot.Vector2]::Zero)
            if (!$page.Team.Encloses($button) -or $button.Position.Y -lt $previous.End.Y + 12 -or
                $button.Size.X -ne $previous.Size.X -or $button.Size.Y -lt 50 -or
                $hit.Position.X -lt 0 -or $hit.End.X -gt $w -or $hit.End.Y -gt $h -or
                !$mode::Highlighted($button,$button.GetCenter(),$false,$false,$true) -or
                $mode::Highlighted($button,$previous.GetCenter(),$false,$true,$true) -or
                $mode::Highlighted($button,$button.GetCenter(),$false,$false,$false)) {
                throw "邀请按钮错位或高亮异常 $size / $count 人"
            }
            foreach ($target in $targets) {
                if ($target.Intersects($button)) { throw "邀请按钮与其他控件重叠 $size / $count 人" }
            }
        }
    }
    if ($bottom -ge $targets[3].Position.Y -or $targets[3].End.Y -ge $menu.Page.BarTop -or
        $targets[0].End.X -ge $targets[1].Position.X -or $targets[3].End.X -ge $targets[4].Position.X) { throw "翻页控件错位 $size" }
    foreach ($box in $targets) {
        $hit = $menu.Page.ButtonBounds($box,[Godot.Vector2]::Zero)
        if ($hit.Position.X -lt 0 -or $hit.Position.Y -lt 0 -or $hit.End.X -gt $w -or $hit.End.Y -gt $h -or
            !$mode::Highlighted($box,$box.GetCenter(),$false,$false,$true) -or
            $mode::Highlighted($box,[Godot.Vector2]::Zero,$false,$true,$true) -or
            $mode::Highlighted($box,$box.GetCenter(),$false,$true,$false) -or
            !$mode::Highlighted($box,[Godot.Vector2]::Zero,$true,$true,$true)) { throw "每日挑战控件边界或焦点异常 $size" }
        foreach ($other in $targets) {
            if (!$box.Equals($other) -and $box.Intersects($other)) { throw "每日挑战点击区域重叠 $size" }
        }
    }
    Write-Output "通过 $size 每日挑战、1 至 4 人队伍、邀请按钮、十行榜单、日期与翻页控件检查"
}
