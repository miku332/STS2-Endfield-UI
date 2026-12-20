#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
if (!$Sts2Dir) { throw '请指定 -Sts2Dir。' }

# 仅使用 Godot 的矩形类型和编译后的布局函数。无需游戏场景和玩家存档。
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$dll = "$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
$type = $mod.GetType('SpireSelect.DialogLayout', $true)
$rules = $mod.GetType('SpireSelect.DialogRules', $true)
$paint = $mod.GetType('SpireSelect.NetworkPaint', $true)
$patch = $mod.GetType('SpireSelect.NetworkWaitPatch', $true)
$waitHook = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($patch)
$overlay = $game.GetType('MegaCrit.Sts2.Core.Nodes.Multiplayer.NMultiplayerTimeoutOverlay', $true)
$client = $game.GetType('MegaCrit.Sts2.Core.Multiplayer.Game.INetGameService', $true)
$flags = [Reflection.BindingFlags]'NonPublic,Static'
$postfix = $patch.GetMethod('Postfix', $flags)
if ($waitHook.declaringType -ne $overlay -or $waitHook.methodName -cne 'Initialize' -or
    !$overlay.GetMethod('Initialize', [type[]]@($client,[bool])) -or
    $postfix.GetParameters()[0].ParameterType -ne $overlay -or $postfix.GetParameters()[1].ParameterType -ne $client) {
    throw '网络等待层接入点不匹配'
}
$intro = $mod.GetType('SpireSelect.IntroNotice', $true)
$screenshot = $mod.GetType('SpireSelect.MapScreenshotNotice', $true)
$deletion = $mod.GetType('SpireSelect.ProfileDeletion', $true)
$afterInit = $mod.GetType('SpireSelect.DialogPatch', $true).GetMethod('AfterInit', $flags)
$hook = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($afterInit)
$generic = $game.GetType('MegaCrit.Sts2.Core.Nodes.Multiplayer.NGenericPopup', $true)
$waitForConfirmation = $generic.GetMethod('WaitForConfirmation')
if ($hook.declaringType -ne $generic -or $hook.methodName -cne 'WaitForConfirmation' -or
    $afterInit.GetParameters()[0].ParameterType -ne $generic -or
    ($afterInit.GetParameters().ParameterType[1..4] -join ',') -cne ($waitForConfirmation.GetParameters().ParameterType -join ',') -or
    $waitForConfirmation.ReturnType -ne [System.Threading.Tasks.Task[bool]]) { throw '通用确认弹窗接入点不匹配' }
$marker = $mod.GetType('SpireSelect.DialogPatch', $true).GetMethod('MarkTimeout', $flags)
$factory = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($marker)
$popup = $game.GetType('MegaCrit.Sts2.Core.Nodes.CommonUi.NErrorPopup', $true)
$create = $popup.GetMethod('Create', $factory.argumentTypes)
if ($factory.declaringType -ne $popup -or $factory.methodName -cne 'Create' -or !$create.IsStatic -or
    $create.ReturnType -ne $popup -or $marker.GetParameters()[0].ParameterType -ne $popup -or
    ($marker.GetParameters().ParameterType[1..4] -join ',') -cne ($create.GetParameters().ParameterType -join ',')) {
    throw '连接超时弹窗重载不匹配'
}
$icon = $mod.GetManifestResourceStream('network-link.png')
try {
    if (!$icon -or (Get-FileHash -InputStream $icon).Hash -ne (Get-FileHash "$root/assets/ui/network-link.png").Hash) {
        throw '断链图标未正确嵌入'
    }
} finally { if ($icon) { $icon.Dispose() } }
$cancel = 'main_menu_ui/GENERIC_POPUP.cancel'
$confirm = 'main_menu_ui/GENERIC_POPUP.confirm'
$quit = 'main_menu_ui/QUIT_CONFIRM_POPUP'
$abandon = 'main_menu_ui/ABANDON_RUN_CONFIRMATION'
$load = 'gameplay_ui/CONFIRM_LOAD_SAVE'
$network = 'main_menu_ui/NETWORK_ERROR'
$ok = 'main_menu_ui/GENERIC_POPUP.ok'
$delete = 'main_menu_ui/PROFILE_SCREEN.DELETE_CONFIRM_POPUP'
$share = 'map/SHARE_POPUP'
$cases = @(
    @("$share.title", "$share.description", $ok, "$share.open", 'MapSaved'),
    @("$share.title", "$share.description", $cancel, "$share.open", 'Unknown'),
    @("$share.title", "$share.description", $ok, 'mod/SHARE_POPUP.open', 'Unknown'),
    @("$share.title", 'map/SHARE_TOAST.description.steam', $ok, "$share.open", 'Unknown'),
    @("$quit.header", "$quit.body", $cancel, $confirm, 'Quit'),
    @("$abandon.header", "$abandon.body", $cancel, $confirm, 'Abandon'),
    @("$load.header", "$load.body", "$load.cancel", "$load.confirm", 'Load'),
    @('settings_ui/RESET_CONFIRMATION.header', 'settings_ui/RESET_GRAPHICS_CONFIRMATION.body', $cancel, $confirm, 'Reset'),
    @('settings_ui/RESET_CONFIRMATION.header', 'settings_ui/RESET_GAMEPLAY_CONFIRMATION.body', $cancel, $confirm, 'Reset'),
    @('main_menu_ui/STEAM_STOPPED_ERROR.title', 'main_menu_ui/STEAM_STOPPED_ERROR.description', [NullString]::Value, 'main_menu_ui/GENERIC_POPUP.ok', 'Error'),
    @("$network.header", "$network.TIMEOUT.body", [NullString]::Value, $ok, 'Timeout'),
    @("$network.header", "$network.HOST.TIMEOUT.body", [NullString]::Value, $ok, 'Timeout'),
    @("$network.header", "$network.LOBBY_FULL.body", [NullString]::Value, $ok, 'Unknown'),
    @("$network.header", "$network.QUIT.body", [NullString]::Value, $ok, 'Unknown'),
    @("$network.header", "$network.TIMEOUT.body", $cancel, $ok, 'Unknown'),
    @("$network.header", "$network.TIMEOUT.body", [NullString]::Value, "$network.report_bug", 'Unknown'),
    @("$quit.header", "$network.TIMEOUT.body", [NullString]::Value, $ok, 'Unknown'),
    @("$quit.header", "$abandon.body", $cancel, $confirm, 'Unknown'),
    @("$abandon.header", "$abandon.body", [NullString]::Value, $confirm, 'Unknown'),
    @("$abandon.header", "$abandon.body", $cancel, 'mod/GENERIC_POPUP.confirm', 'Unknown'),
    @("$delete.title", "$delete.description", "$delete.cancel", "$delete.delete", 'DeleteProfile'),
    @("$delete.title", "$delete.description", $cancel, $confirm, 'Unknown'),
    @("$delete.title", "$delete.description", "$delete.delete", "$delete.cancel", 'Unknown'),
    @("$delete.title", "$delete.description", [NullString]::Value, "$delete.delete", 'Unknown'),
    @("$delete.title", "$abandon.body", "$delete.cancel", "$delete.delete", 'Unknown'),
    @("$delete.title", "$delete.description", "$delete.cancel", 'mod/PROFILE_SCREEN.DELETE_CONFIRM_POPUP.delete', 'Unknown')
)
foreach ($case in $cases) {
    $actual = $rules::Identify($case[0], $case[1], $case[2], $case[3])
    if ($actual.ToString() -cne $case[4]) { throw "弹窗识别错误 $case / $actual" }
}
foreach ($case in @(@('FirstRun','None','None'), @('Tutorial','Cross','Check'),
        @('MapSaved','Check','Folder'), @('DeleteProfile','Cross','Trash'), @('Quit','Cross','Check'))) {
    if ($rules::Icon($case[0], $false).ToString() -cne $case[1] -or $rules::Icon($case[0], $true).ToString() -cne $case[2]) {
        throw "弹窗按钮图标错误 $case"
    }
}
$first = $intro::Parse('FirstRun', "先尝试单人模式了解规则`n`n提醒！", $true)
$guide = $intro::Parse('Tutorial', "Try Slay the Spire!`r`n`r`nUse tips to help you?", $false)
if (!$first.Warning -or $first.First.Mark -cne '单人模式' -or $first.Second -cne '了解规则' -or $first.Third -cne '提醒！' -or
    $guide.Warning -or $guide.First.Mark -cne 'Slay the Spire' -or $guide.Second -cne 'Use tips' -or $guide.Third -cne 'to help you?') {
    throw '提示段落或高亮文字错误'
}
foreach ($path in 'screens/map.png', ('示例目录[1]\' * 16 + 'map.png')) {
    $value = $screenshot::Parse("[gold]Saved[/gold]`r`n`r`n$path")
    if ($value.Caption -cne 'Saved' -or $value.FileName -cne 'map.png' -or ($value.Directory + $value.FileName) -cne $path) {
        throw '截图路径显示不完整'
    }
}
foreach ($invalid in 'unknown', "[gold]Saved[/gold]`n`nmissing", "[gold]Saved[/gold]`n`nfolder/") {
    try { $null = $screenshot::Parse($invalid) }
    catch [InvalidOperationException] { continue }
    throw '未知截图内容未回退'
}
foreach ($id in 1..3) {
    $slot = "${id}号存档"
    $body = "[gold]$slot[/gold]将清除，含记录。`n`n[red][sine]不可撤销！[/sine][/red]"
    $zhText = $deletion::Parse("删除${slot}？", $body, $true)
    $enText = $deletion::Parse("Delete Profile ${id}?", "Data in [gold]Profile $id[/gold] will be lost, including records.`r`n`r`n[red][sine]Permanent![/sine][/red]", $false)
    if ($zhText.Slot -cne $slot -or $zhText.Prefix -or $zhText.Suffix -cne '将清除，' -or $zhText.Details -cne '含记录。' -or
        $zhText.Warning -cne '不可撤销！' -or $enText.Slot -cne "Profile $id" -or $enText.Prefix -cne 'Data in' -or
        $enText.Suffix -cne 'will be lost, including' -or $enText.Details -cne 'records.' -or $enText.Warning -cne 'Permanent!') {
        throw "删除存档提示内容错误 $id"
    }
    foreach ($invalid in $body.Replace($slot,'其他存档'), $body.Replace('[gold]',''), $body.Split("`n")[0], "$body`n补充说明") {
        try { $null = $deletion::Parse("删除${slot}？", $invalid, $true) }
        catch [InvalidOperationException] { continue }
        throw '无法完整显示的删除提示未回退'
    }
}
foreach ($kind in 'FirstRun', 'Tutorial', 'MapSaved', 'DeleteProfile', 'Abandon', 'Reset', 'Disconnect', 'Mods', 'Load', 'Error', 'Quit') {
    if ($type::Accent($kind, $true, $true, $false, $false) -ne ($kind -eq 'Quit') -or
        $type::Accent($kind, $true, $true, $false, $true) -or
        !$type::Accent($kind, $false, $true, $true, $true)) { throw "静止或取消高亮错误 $kind" }
}
if (!$type::Accent('Error', $true, $false, $false, $false)) { throw '单按钮提示未突出操作' }
if (!$type::Accent('Timeout', $true, $false, $false, $false) -or
    $type::InitialWidth('Timeout') -ne 680 -or $type::InitialWidth('Error') -ne 644) { throw '超时提示与普通错误框样式混淆' }

foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w, $h = $size
    $viewport = [Godot.Vector2]::new($w, $h)
    foreach ($zh in $true,$false) {
        $notice = $intro::Layout($viewport, $zh)
        $expected = if ($zh) { [Godot.Vector2]::new(708,469) } else { [Godot.Vector2]::new(754,463) }
        if (!$notice.Size.IsEqualApprox($expected)) { throw '首局提醒或教程偏离预览' }
        foreach ($button in $notice.Cancel, $notice.Confirm) {
            foreach ($hint in $true,$false) {
                $label = $type::PlainLabel($button.Size, $hint)
                if (!($label.GetCenter() + $button.Position).IsEqualApprox($button.GetCenter()) -or $label.Size.X -lt 135 -or
                    ($hint -and $label.End.X -gt $button.Size.X - 70)) { throw '多人首局按钮文字没有居中或与按键提示重叠' }
            }
        }
        $normal = $screenshot::Layout($viewport, $zh, 32)
        $long = $screenshot::Layout($viewport, $zh, 192)
        if ($long.BarTop - $normal.BarTop -ne 160) { throw '截图保存弹窗没有为长路径留出空间' }
        foreach ($panel in $notice,$normal,$long) {
            $bounds = [Godot.Rect2]::new($panel.OriginIn([Godot.Transform2D]::Identity), $panel.Size * $panel.Scale)
            if (!$bounds.GetCenter().IsEqualApprox($viewport / 2.0) -or $bounds.Position.X -lt 0 -or $bounds.Position.Y -lt 0 -or
                $panel.Cancel.End.X + 20 -ne $panel.Confirm.Position.X -or $panel.Cancel.Position.Y -le $panel.BarTop -or
                !$panel.Highlight($false, $panel.Cancel.GetCenter(), $false, $false, $true) -or
                $panel.Highlight($true, $panel.Cancel.GetCenter(), $false, $true, $true)) { throw "特殊弹窗布局或点击范围错误 $size" }
        }
        $dialog = $deletion::Layout($viewport, $zh)
        $expected = if ($zh) { [Godot.Vector2]::new(708,472) } else { [Godot.Vector2]::new(754,457) }
        $frame = [Godot.Rect2]::new($dialog.OriginIn([Godot.Transform2D]::Identity), $dialog.Size * $dialog.Scale)
        if (!$dialog.Size.IsEqualApprox($expected) -or !$frame.GetCenter().IsEqualApprox($viewport / 2.0) -or
            $frame.Position.X -lt 0 -or $frame.Position.Y -lt 0 -or $dialog.Cancel.End.X + 20 -ne $dialog.Confirm.Position.X -or
            $dialog.Confirm.End.X -ne $expected.X - 32 -or $dialog.Cancel.Position.X -ne 32 -or
            !$dialog.Highlight($false, $dialog.Cancel.GetCenter(), $false, $false, $true) -or
            $dialog.Highlight($true, $dialog.Cancel.GetCenter(), $false, $true, $true) -or
            !$dialog.Highlight($true, $dialog.Confirm.GetCenter(), $true, $true, $true) -or
            $dialog.Highlight($true, $dialog.Confirm.GetCenter(), $false, $false, $false)) { throw "删除确认布局或焦点异常 $size" }
    }
    $wait = $paint::WaitBounds($viewport)
    $timeout = [Activator]::CreateInstance($type, [object[]]@($viewport, $false, $type::InitialWidth('Timeout'), [float]40))
    $frame = [Godot.Rect2]::new($timeout.OriginIn([Godot.Transform2D]::Identity), $timeout.Size * $timeout.Scale)
    $button = [Godot.Rect2]::new($frame.Position + $timeout.Confirm.Position * $timeout.Scale, $timeout.Confirm.Size * $timeout.Scale)
    if (!$wait.GetCenter().IsEqualApprox($viewport / 2.0) -or !$frame.GetCenter().IsEqualApprox($viewport / 2.0) -or
        !$frame.Encloses($wait) -or !$frame.Encloses($button) -or $timeout.Cancel.HasArea() -or
        !$timeout.Highlight($true, $timeout.Confirm.GetCenter(), $false, $false, $true)) { throw "网络提示位置或点击范围异常 $size" }
    if ($w -eq 1920 -and $h -eq 1080 -and (!$wait.IsEqualApprox([Godot.Rect2]::new(655,444,610,192)) -or
        !$frame.IsEqualApprox([Godot.Rect2]::new(620,355,680,370)) -or
        !$button.IsEqualApprox([Godot.Rect2]::new(811,629,298,74)))) { throw '网络提示偏离确认稿' }
    foreach ($native in $viewport, [Godot.Vector2]::new(522,600), [Godot.Vector2]::new(475,535)) {
        $parent = [Godot.Transform2D]::new([float]0, ($viewport - $native) / 2.0)
        foreach ($paired in $true, $false) {
            foreach ($height in 38, 40, 80.25, 150, 190, 580) {
                $width = if ($height -gt 150) { 864 } else { 644 }
                $dialog = [Activator]::CreateInstance($type, [object[]]@($viewport, $paired, [float]$width, [float]$height))
                $origin = $parent * $dialog.OriginIn($parent)
                $offset = [Godot.Transform2D]::new([float]0, $parent.Origin + [Godot.Vector2]::new(72,-34))
                if (!($offset * $dialog.OriginIn($offset)).IsEqualApprox($origin)) {
                    throw "父节点偏移时弹窗没有保持居中 $size / $height"
                }
                $rect = [Godot.Rect2]::new($origin, $dialog.Size * $dialog.Scale)
                if (!$rect.GetCenter().IsEqualApprox($viewport / 2.0) -or $rect.Position.X -lt 0 -or $rect.Position.Y -lt 0 -or
                    $dialog.Cancel.Intersects($dialog.Confirm) -or $dialog.Body.Size.Y -lt $height -or
                    $dialog.Body.End.Y -gt $dialog.BarTop - 47 -or $dialog.Cancel.HasArea() -ne $paired) {
                    throw "弹窗布局异常 $size / $height"
                }
                if ($w -eq 1920 -and $h -eq 1080 -and $height -le 40 -and !$rect.IsEqualApprox([Godot.Rect2]::new(638,355,644,370))) {
                    throw '退出弹窗偏离设计稿'
                }
                if (!$paired -and ($dialog.Confirm.GetCenter().X -ne $width / 2 -or
                    $dialog.Highlight($false, $dialog.Confirm.GetCenter(), $true, $true, $true))) {
                    throw "单按钮位置或焦点异常 $size"
                }
                foreach ($yes in $true, $false) {
                    if (!$yes -and !$paired) { continue }
                    $choice = if ($yes) { $dialog.Confirm } else { $dialog.Cancel }
                    $hit = [Godot.Rect2]::new($origin + $choice.Position * $dialog.Scale, $choice.Size * $dialog.Scale)
                    $mouse = ($hit.GetCenter() - $origin) / $dialog.Scale
                    if (!$rect.Encloses($hit) -or !$dialog.Highlight($yes, $mouse, $false, $false, $true) -or
                        $dialog.Highlight(!$yes, $mouse, $false, $true, $true) -or
                        $dialog.Highlight($yes, $mouse, $true, $false, $true) -or
                        !$dialog.Highlight($yes, $mouse, $true, $true, $true) -or
                        $dialog.Highlight($yes, $mouse, $false, $true, $false) -or
                        ($paired -and $dialog.Highlight($yes, [Godot.Vector2]::new($width/2,$mouse.Y), $false, $true, $true))) {
                        throw "按钮范围或焦点错误 $size / $yes"
                    }
                }
            }
        }
    }
    Write-Output "通过 $size / 中英文首局提醒、教程、截图、删除确认、网络等待与超时弹窗、36 组弹窗位置、正文高度和单、双按钮检查"
}
