#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
if (!$Sts2Dir) { throw '请指定 -Sts2Dir。' }

# 只检查程序集接口、布局与模拟队伍数据，不实例化游戏控件或读取存档。
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/GodotSharp.dll")
$dll = "$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
$type = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
$resume = $mod.GetType('SpireSelect.Modes.ResumeLayout', $true)
$game = [Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/sts2.dll")
$screen = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NMultiplayerLoadGameScreen', $true)
$lobby = $game.GetType('MegaCrit.Sts2.Core.Multiplayer.Game.Lobby.LoadRunLobby', $true)
$view = $mod.GetType('SpireSelect.Modes.ResumeView', $true)
if (!$view.GetMethod('Create',[type[]]@($screen,[bool])) -or
    $screen.GetField('_runLobby',[Reflection.BindingFlags]'NonPublic,Instance').FieldType -ne $lobby -or
    !$screen.GetMethod('InitializeAsHost') -or !$screen.GetMethod('InitializeAsClient') -or
    !$lobby.GetMethod('SetReady',[type[]]@([bool])) -or !$lobby.GetProperty('Run')) {
    throw '多人读档准备界面的大厅接口不匹配'
}
$player = $lobby.GetProperty('Players').PropertyType.GetGenericArguments()[0]
if ($player.GetField('id').FieldType -ne [uint64] -or $player.GetField('isReady').FieldType -ne [bool]) {
    throw '读档成员连接或准备字段不匹配'
}
$selection = $mod.GetType('SpireSelect.Selection.SelectionSurface',$true)
$selectView = $mod.GetType('SpireSelect.Selection.SelectionView',$true)
$selectScreen = $game.GetType('MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectScreen',$true)
$startLobby = $game.GetType('MegaCrit.Sts2.Core.Multiplayer.Game.Lobby.StartRunLobby',$true)
$inviteButton = $game.GetType('MegaCrit.Sts2.Core.Nodes.Multiplayer.NInvitePlayersButton',$true)
if ($selectScreen.GetProperty('Lobby').PropertyType -ne $startLobby -or
    !$selectScreen.GetMethod('InitializeMultiplayerAsHost') -or !$selectScreen.GetMethod('InitializeMultiplayerAsClient') -or
    $selectView.GetField('invite',[Reflection.BindingFlags]'NonPublic,Instance').FieldType -ne $inviteButton -or
    !$inviteButton.GetMethod('Initialize',[type[]]@($startLobby))) { throw '标准多人选人页或邀请接口不匹配' }

# 模拟加入者视角，以本地名字函数代替平台接口。不得改变大厅里的玩家顺序。
$member = $mod.GetType('SpireSelect.Modes.PartyMember',$true)
$parameters = $member.GetMethod('SyncLive').GetParameters()
$roster = [Activator]::CreateInstance($parameters[0].ParameterType)
$players = [Activator]::CreateInstance($startLobby.GetProperty('Players').PropertyType)
$playerType = $players.GetType().GetGenericArguments()[0]
function Assert-LiveParty([string]$order, [bool]$ready) {
    $member::SyncLive($roster, $players, 2, 0, { param($platform,$id) "Player $id" })
    if (($roster.Id -join ',') -ne $order -or $roster[0].Ready -ne $ready -or $roster[0].Name -ne 'Player 2') {
        throw "选人页队伍顺序或准备状态错误 $order"
    }
    foreach ($entry in $roster) { if ($entry.Name -ne "Player $($entry.Id)") { throw '成员变动后名字错位' } }
}
foreach ($id in 1..4) {
    $entry = [Activator]::CreateInstance($playerType)
    $entry.id = $id
    $players.Add($entry)
    if ($id -eq 2) { Assert-LiveParty '2,1' $false }
}
$remote = $players[3]
$remote.isReady = $true
$players[3] = $remote
$local = $players[1]
$local.isReady = $true
$players[1] = $local
Assert-LiveParty '2,1,3,4' $true
if (($players.id -join ',') -ne '1,2,3,4') { throw '原版大厅顺序被改变' }
$players.RemoveAt(2)
Assert-LiveParty '2,1,4' $true
if (!$roster[2].Ready -or $roster[1].Ready) { throw '队友离开后准备状态错位' }
$local.isReady = $false
$players[1] = $local
$players.RemoveAt(2)
$players.RemoveAt(0)
Assert-LiveParty '2' $false
$players.Clear()
$member::SyncLive($roster, $players, 2, 0, { throw '不应读取空队伍名字' })
if ($roster.Count) { throw '退出后残留上次队伍' }

$art = [Godot.Vector2]::new(380, 288)
$offset = [Godot.Vector2]::new(-27, 38)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w, $h = $size
    $zoom = [float][Math]::Min($w / 1920, $h / 1080)
    $surface = [Activator]::CreateInstance($selection, [object[]]@([float]($w/$zoom),[float]($h/$zoom),$zoom))
    # 以单人 1080p 构图中底栏上沿为基准。多人缩小立绘后仍要覆盖到同一条线。
    foreach ($blitz in $false,$true) {
        $party = [Activator]::CreateInstance($selection, [object[]]@([float]($w/$zoom),[float]($h/$zoom),$zoom,$blitz))
        $origin = $party.PartyPortraitOrigin
        $crop = $origin.Y + 895 * $party.PartyPortraitScale
        if (!$origin -or $origin.X -ne $party.PartyPortraitX -or [Math]::Abs($crop - $party.FooterTop) -gt .01) {
            throw "多人立绘与底栏未对齐 $size / 极速 $blitz"
        }
    }
    $header = $surface.PartyHeader
    if ([Math]::Abs($header.End.X + 72 - $w/$zoom) -gt .01 -or
        $surface.PartyPortraitX + 498 * $surface.PartyPortraitScale -ge $header.Position.X) {
        throw "标准多人选人页队伍位置或立绘间距异常 $size"
    }
    foreach ($count in 1..4) {
        $previous = $header
        for ($index = 0; $index -lt $count; $index++) {
            $row = $surface.PartyRow($index)
            if ([Math]::Abs($previous.End.Y - $row.Position.Y) -gt .01 -or $row.Size.Y -ne 76 -or
                $row.Position.X -ne $header.Position.X) { throw "选人队伍行错位 $size / $index" }
            $previous = $row
        }
        $button = $surface.Invite($count)
        if ([Math]::Abs($button.Position.Y - $previous.End.Y - 18) -gt .01 -or $button.End.Y -ge $surface.FooterTop -or
            !$type::Highlighted($button,$button.GetCenter(),$false,$false,$true) -or
            $type::Highlighted($button,$previous.GetCenter(),$false,$true,$true) -or
            !$type::Highlighted($button,$previous.GetCenter(),$true,$true,$true) -or
            $type::Highlighted($button,$button.GetCenter(),$false,$true,$false)) { throw "选人邀请位置或焦点错误 $size" }
        # 原生容器随人数重排，父菜单有震动偏移，画布另有缩放。
        $parent = [Godot.Transform2D]::new(0,[Godot.Vector2]::new(56,25+60*$count))
        $canvas = [Godot.Transform2D]::new([Godot.Vector2]::new($zoom,0),[Godot.Vector2]::new(0,$zoom),[Godot.Vector2]::new(20,-20))
        $hit = $surface.InviteBounds($count,$parent,$canvas)
        if (!($parent * $hit).IsEqualApprox($canvas * $button)) { throw "邀请按钮点击区域偏移 $size / $count" }
        $layout = [Activator]::CreateInstance($type, [object[]]@([float]$w,[float]$h,$count))
        $page = [Activator]::CreateInstance($resume, [object[]]@($layout))
        $previous = $page.Stats
        for ($index = 0; $index -lt $count; $index++) {
            $row = $page.Row($index)
            if ($row.Intersects($page.Art) -or $row.Position.Y -lt $previous.End.Y - .01 -or
                $row.End.Y -ge $layout.Page.BarTop) { throw "多人读档成员越界 $size / $index" }
            $previous = $row
        }
        foreach ($target in @($layout.Back,$page.Cancel,$page.Ready)) {
            $hit = $layout.Page.ButtonBounds($target,[Godot.Vector2]::Zero)
            if ($hit.Position.X -lt 0 -or $hit.End.X -gt $w -or $hit.End.Y -gt $h -or
                $target.Intersects($page.Note) -or $target.Intersects($page.Art) -or
                !$type::Highlighted($target,$target.GetCenter(),$false,$false,$true) -or
                $type::Highlighted($target,$target.GetCenter(),$false,$true,$false)) {
                throw "多人读档操作区域异常 $size"
            }
        }
        $texture = [Godot.Vector2]::new($w,$h+60)
        $source = $page.Source($texture)
        $bounds = [Godot.Rect2]::new([Godot.Vector2]::Zero,$texture)
        if (!$bounds.Grow(.01).Encloses($source) -or $page.Art.Intersects($page.Stats) -or
            [Math]::Abs($source.Size.X / $source.Size.Y - $page.Art.Size.X / $page.Art.Size.Y) -gt .001 -or
            $page.HeroOrigin.X -le $page.Art.Position.X -or $page.HeroOrigin.X -ge $page.Art.End.X) {
            throw "多人读档角色裁切或缩放异常 $size"
        }
    }
    foreach ($count in 2, 3, 4, 5) {
        $layout = [Activator]::CreateInstance($type, [object[]]@([float]$w, [float]$h, $count))
        $page = $layout.Page
        foreach ($extra in $false, $true) {
            $slot = if ($count -le 3) { $layout.Lobby } else { $layout.LanHost }
            if ($slot.End.Y -gt $page.BarTop -or $slot.End.X -gt $page.Width) { throw "联机入口越界 $size" }
            foreach ($progress in 0, 0.25, 0.5, 0.8, 1) {
                $last = $null
                foreach ($i in 0..($count-1)) {
                    $box = if ($count -le 3) { $layout.HomeCard($i, $progress, $extra) } else { $layout.Card($i, $progress) }
                    if ($box.Position.Y -lt $page.Top + 310 -or $box.End.Y -ge $page.BarTop -or
                        ($extra -and $slot.Intersects($box)) -or ($last -and $last.Intersects($box))) {
                        throw "多人卡片重叠 $size / $count / $i"
                    }
                    if (!$i) { $left = $box.Position.X }
                    $last = $box
                    $hit = $page.ButtonBounds($box, $offset)
                    if (!(($hit.Position + $offset).IsEqualApprox($box.Position * $page.Scale)) -or
                        !$hit.Size.IsEqualApprox($box.Size * $page.Scale)) { throw "多人点击范围错位 $size" }
                    if ($count -eq 2) {
                        $image = $type::WideArtwork($box.Size.Y, $progress, $art)
                        if ($box.Size.X - $image.End.X -lt 386 -or
                            [Math]::Abs($image.Size.Aspect() - $art.Aspect()) -gt 0.001) { throw "宽卡布局错误 $size" }
                    } elseif ($count -eq 3) {
                        $image = $type::Artwork($box.Size.X, $progress, $art)
                        if ($box.Size.Y - $image.End.Y -lt 158) { throw "存档描述空间不足 $size" }
                    }
                }
                if ([Math]::Abs($left + $last.End.X - $page.Width) -gt 0.01) { throw "多人选项未居中 $size" }
            }
        }
    }
    foreach ($count in 0, 1, 2, 3, 4, 5, 11, 20) {
        $layout = [Activator]::CreateInstance($type, [object[]]@([float]$w, [float]$h, $count))
        foreach ($lanHeight in 0, 156, 240) {
            $area = $layout.FriendArea($lanHeight)
            if ($area.Position.Y -lt $layout.FriendPanel.Position.Y + $lanHeight - 0.01 -or
                $area.End.Y -gt $layout.Page.BarTop -or $layout.RefreshButton.Intersects($layout.FriendPanel)) {
                throw "好友页入口遮挡 $size"
            }
            $boxes = @()
            for ($i = 0; $i -lt $count; $i++) {
                $box = $layout.Friend($i, $lanHeight)
                if (!$area.Grow(0.01).Encloses($box) -or $box.Size.Y -lt 52) { throw "好友按钮越界 $size" }
                foreach ($other in $boxes) {
                    if ($other.Intersects($box)) { throw "好友按钮重叠 $size" }
                }
                if (!$type::Highlighted($box, $box.GetCenter(), $false, $false, $true) -or
                    $type::Highlighted($box, $box.GetCenter(), $true, $false, $true)) { throw "好友焦点错误 $size" }
                $boxes += $box
            }
        }
    }
    Write-Host "通过 $size / 多人首页、存档布局、1 至 4 人标准选人与邀请、读档准备页、大厅入口、建房和好友列表"
}
