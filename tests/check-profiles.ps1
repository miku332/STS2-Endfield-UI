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
$profile = $game.GetType("$ns.ProfileScreen.NProfileScreen",$true)
$view = $mod.GetType('SpireSelect.Modes.ProfileView',$true)
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
if (!$view.GetConstructor([type[]]@($profile,[bool])) -or !$profile.IsSubclassOf($game.GetType("$ns.MainMenu.NSubmenu",$true)) -or
    !$profile.GetMethod('Refresh') -or !$profile.GetMethod('ShowLoading') -or
    !$game.GetType("$ns.MainMenu.NMainMenu",$true).GetMethod('OpenProfileScreen')) { throw '存档选择页接口不匹配' }
foreach ($name in 'NProfileButton','NDeleteProfileButton') {
    $button = $game.GetType("$ns.ProfileScreen.$name",$true)
    if (!$button.GetMethod('Initialize',[type[]]@($profile,[int])) -or !$button.GetMethod('OnRelease',$flags)) {
        throw "无法识别原版存档控件 $name"
    }
}
$info = $mod.GetType('SpireSelect.Modes.ProfileInfo',$true)
foreach ($language in 'zh-Hans','en') {
    $culture = [Globalization.CultureInfo]::GetCultureInfo($language)
    $pattern = if ($language -eq 'zh-Hans') { 'yyyy MMMM d， tt h:mm' } else { 'MMMM d, yyyy h:mm tt' }
    if ($null -ne $info::Read($false,'空存档',$pattern,$culture)) { throw '空存档不应显示日期与时长' }
    foreach ($hour in 0,1,12,21,23) {
        $stamp = [datetime]::new(2026,12,9,$hour,5,0)
        $source = $stamp.ToString($pattern,$culture)
        $value = $info::Read($true,"Playtime`r`n126:38:42`r`n`r`nUpdated`r`n$source",$pattern,$culture)
        if ($value.Duration -ne '126:38:42' -or $value.Date -ne '2026.12.09' -or $value.Clock -ne $stamp.ToString('HH:mm')) {
            throw "存档日期或游玩时长错误 $source / $value"
        }
    }
    $fallback = $info::Read($true,"游玩时长`n???`n`n存档于`n原始时间",$pattern,$culture)
    if ($fallback.Duration -ne '???' -or $fallback.Date -ne '原始时间' -or $fallback.Clock) { throw '未知时间未保留原文' }
}
if ((Get-Content -Raw -LiteralPath "$root/src/Modes/ProfileView.cs") -match '\bhot\s*=\s*current\b') {
    throw '当前存档标记不应强制触发卡片高亮'
}
$mode = $mod.GetType('SpireSelect.Modes.ModeLayout',$true)
$layout = $mod.GetType('SpireSelect.Modes.ProfileLayout',$true)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    $menu = [Activator]::CreateInstance($mode,[object[]]@([float]$w,[float]$h,3))
    $page = [Activator]::CreateInstance($layout,[object[]]@($menu))
    foreach ($sweep in 0,.25,.5,.75,1) {
        $end = 0
        foreach ($index in 0,1,2) {
            $card = $page.Card($index,$sweep)
            $delete = $page.Delete($index)
            if ($card.Position.X -lt $end -or $card.End.X -gt $menu.Page.Width -or
                $card.Position.Y -lt $menu.Page.Top+320 -or $delete.End.Y -ge $menu.Page.BarTop -or
                [Math]::Abs($delete.Position.Y-$card.End.Y-22) -gt .01 -or
                [Math]::Abs($card.GetCenter().X-$delete.GetCenter().X) -gt .01 -or
                $card.HasPoint($delete.GetCenter()) -or $delete.Size.X -ne 176 -or $delete.Size.Y -ne 54) {
                throw "存档和删除区域越界或错位 $size / $index / $sweep"
            }
            $outside = [Godot.Vector2]::Zero
            if ($mode::Highlighted($card,$outside,$false,$true,$true) -or
                !$mode::Highlighted($card,$card.GetCenter(),$false,$false,$true) -or
                $mode::Highlighted($card,$delete.GetCenter(),$false,$true,$true) -or
                !$mode::Highlighted($card,$outside,$true,$true,$true) -or
                $mode::Highlighted($card,$card.GetCenter(),$true,$false,$true)) {
                throw "存档卡片悬停或方向导航高亮错误 $size / $index / $sweep"
            }
            $end = $card.End.X+29.99
        }
        if ([Math]::Abs($page.Card(1,$sweep).GetCenter().X-$menu.Page.Width/2) -gt .01 -or
            [Math]::Abs($page.Card(0,$sweep).End.Y-$menu.Page.Top-786) -gt .01) { throw "三栏布局偏移 $size" }
    }
    Write-Output "通过 $size 存档选择布局、悬停与删除区域检查"
}
