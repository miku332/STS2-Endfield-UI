#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))

# 只定义派生类型的元数据，不实例化界面，也不依赖本机安装的其他模组。
$scope = $mod.GetType('SpireSelect.UiScope', $true)
$assembly = [Reflection.Emit.AssemblyBuilder]::DefineDynamicAssembly([Reflection.AssemblyName]::new('TestUi'), 'RunAndCollect')
$module = $assembly.DefineDynamicModule('TestUi')
foreach ($name in 'Screens.MainMenu.NSubmenu','Screens.CharacterSelect.NCharacterSelectScreen',
    'Screens.Settings.NSettingsScreen','Screens.Map.NMapScreen','Multiplayer.NGenericPopup','CommonUi.NBackButton') {
    $native = $game.GetType("MegaCrit.Sts2.Core.Nodes.$name", $true)
    if (!$scope::IsGameType($native)) { throw "无法识别原版控件 $name" }
    if (!$native.IsSealed) {
        $custom = $module.DefineType("TestUi.$name", 'Public,Abstract', $native)
        if ($scope::IsGameType($custom)) { throw "误接管第三方派生控件 $name" }
    }
}

# 在同一个按钮上切换鼠标和方向导航。禁用、松开或移出后不能保留按下反馈。
$layout = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
$button = $mod.GetType('SpireSelect.ButtonState', $true)
$box = [Godot.Rect2]::new(12, 30, 100, 40)
$state = [Activator]::CreateInstance($button)
foreach ($mask in 0..127) {
    $enabled, $nav, $focused, $inside, $mouse, $key, $motion = 0..6 | ForEach-Object { [bool]($mask -band (1 -shl $_)) }
    $pointer = $inside ? $box.GetCenter() : $box.End
    $hot = $layout::Highlighted($box, $pointer, $nav, $focused, $enabled)
    $pressed = $button::Held($hot, $mouse, $key)
    $state = $state.Step($enabled, $hot, $pressed, 0.2, $motion)
    $expectedHot = $enabled -and (($nav -and $focused) -or (!$nav -and $inside))
    $expectedDown = $enabled -and ($key -or ($mouse -and $expectedHot))
    if ($hot -ne $expectedHot -or $state.Pressed -ne $expectedDown -or $state.Sweep -ne [int]($expectedHot -or $expectedDown)) {
        throw "按钮状态残留 $mask"
    }
}

# 四人队伍反复离开、重连和切换准备状态。新局将本地玩家置顶，读档始终保持存档顺序。
$member = $mod.GetType('SpireSelect.Modes.PartyMember', $true)
$liveArgs = $member.GetMethod('SyncLive').GetParameters()
$saveArgs = $member.GetMethod('RefreshSaved').GetParameters()
$live = [Activator]::CreateInstance($liveArgs[0].ParameterType)
$saved = [Activator]::CreateInstance($saveArgs[0].ParameterType)
$players = [Activator]::CreateInstance($liveArgs[1].ParameterType)
$online = [Activator]::CreateInstance($saveArgs[1].ParameterType)
$startType = $players.GetType().GetGenericArguments()[0]
$loadType = $online.GetType().GetGenericArguments()[0]
foreach ($id in 1..4) { $saved.Add([Activator]::CreateInstance($member,@([uint64]$id,"P$id",$null,$false,$false))) }
foreach ($mask in 0..255) {
    $players.Clear()
    $online.Clear()
    $ids = @()
    foreach ($id in 4..1) {
        $bit = 1 -shl ($id - 1)
        if (!($mask -band $bit)) { continue }
        $ids += $id
        $start = [Activator]::CreateInstance($startType)
        $load = [Activator]::CreateInstance($loadType)
        $start.id = $load.id = $id
        $start.isReady = $load.isReady = [bool]($mask -band ($bit -shl 4))
        $players.Add($start)
        $online.Add($load)
    }
    if ($member::RefreshSaved($saved, $online) -ne $ids.Count -or ($saved.Id -join ',') -ne '1,2,3,4') { throw "读档人数或顺序错误 $mask" }
    foreach ($row in $saved) {
        $connected = $ids -contains $row.Id
        if ($row.Connected -ne $connected -or $row.Ready -ne ($connected -and [bool]($mask -band (16 -shl ($row.Id - 1))))) {
            throw "读档连接或准备状态错误 $mask"
        }
    }
    foreach ($local in 1..4) {
        $member::SyncLive($live,$players,$local,0,{ param($platform,$id) "P$id" })
        $order = if ($ids -contains $local) { @($local) + @($ids | Where-Object { $_ -ne $local }) }
        if (($live.Id -join ',') -ne ($order -join ',') -or ($players.id -join ',') -ne ($ids -join ',')) { throw "新局队伍错位 $mask / $local" }
        foreach ($row in $live) {
            if ($row.Name -ne "P$($row.Id)" -or $row.Ready -ne [bool]($mask -band (16 -shl ($row.Id - 1)))) { throw "成员状态残留 $mask / $local" }
        }
    }
}
# 超过四人的扩展大厅交还原界面，不留下被截断的队伍。
$extra = [Activator]::CreateInstance($startType)
$extra.id = 5
$players.Add($extra)
$prior = $live.Id -join ','
$unsupported = $false
try { $member::SyncLive($live,$players,4,0,{ param($platform,$id) "P$id" }) }
catch [InvalidOperationException] { $unsupported = $true }
if (!$unsupported -or ($live.Id -join ',') -ne $prior) { throw '扩展大厅没有在改动列表前退出' }
Write-Host '通过第三方控件识别、128 组输入、1024 组新局和 256 组读档队伍状态检查。'
