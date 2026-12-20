#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/GodotSharp.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$energy = $mod.GetType('SpireSelect.Combat.EnergyReading', $true)
$turn = $mod.GetType('SpireSelect.Combat.TurnDisplay', $true)
$layout = $mod.GetType('SpireSelect.Combat.PileLayout', $true)

foreach ($max in 0,1,3,4,6,12,13,1000) {
    foreach ($current in 0,1,2,3,4,12,500,999999999) {
        $value = $energy::Parse("$current/$max")
        $segments = $max -in (1..12) ? $max : 1
        $ratio = $max -eq 0 ? 0 : [Math]::Min(1.0, $current / $max)
        if ($value.Current -ne $current -or $value.Maximum -ne $max -or $value.Segments -ne $segments) {
            throw "能量数字或分段错误 $current/$max"
        }
        for ($i = 0; $i -lt $segments; $i++) {
            $expected = $segments -eq 1 ? $ratio : [int]($i -lt $current)
            if ([Math]::Abs($value.Fill($i) - $expected) -gt .0001) { throw "能量弧线错误 $current/$max" }
        }
    }
}
foreach ($case in @('结束第1回合',1,$true,'结束回合'),@('End Turn 101',101,$false,'END TURN'),
    @('取消',3,$true,'取消'),@('Cancel',3,$false,'Cancel'),@('等待其他玩家',3,$true,'等待其他玩家')) {
    if ($turn::ActionText($case[0],$case[1],$case[2]) -cne $case[3]) { throw "回合按钮文字异常 $case" }
}

# 以原版 expand 画布的逻辑尺寸核对位置，包含消耗牌堆首次出现时的 1.25 倍计数动画。
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $scale = [Math]::Min($size[0] / 1920, $size[1] / 1080)
    $w = $size[0] / $scale
    $icon = [Godot.Rect2]::new(1,-14,72,72)
    $point = $layout::CountCenter($false,$true,$icon)
    if ($point -ne $icon.GetCenter() -or ($point.X + 21 * 1.25) -gt $icon.End.X -or
        ($point.Y + 24 * 1.25) -gt $icon.End.Y -or ($w - 90 + $point.X + 35) -gt $w) {
        throw "消耗牌堆计数未居中或动画越界 $size"
    }
    $draw = $layout::CountCenter($true,$false,$icon)
    $discard = $layout::CountCenter($false,$false,$icon)
    if ($draw.X -lt 100 -or $discard.X -gt -20 -or $draw.Y -ne 40 -or $discard.Y -ne 40) {
        throw '牌堆数字位置错误'
    }
}
Write-Host '战斗操作区 64 组能量、5 组回合按钮文字、多种窗口的牌堆布局检查通过。'

$bands = $mod.GetType('SpireSelect.Combat.HealthBands', $true)
# 按原版图层的显示终点核对受伤缓降、中毒、灾厄、致命预览、空血以及越界值。
foreach ($case in @(127,124,0,124,0,(124/127),0,(124/127),0),
    @(100,90,0,80,0,.9,0,.8,0), @(200,180,160,100,40,.9,.8,.5,.2),
    @(100,60,60,0,0,.6,.6,0,0), @(100,60,60,0,40,.6,.6,0,.4),
    @(80,0,0,0,0,0,0,0,0), @(80,85,0,80,-6,1,0,1,0), @(0,80,1,80,5,0,0,0,0)) {
    $result = $bands::Read($case[0],$case[1],$case[2],$case[3],$case[4])
    $actual = @($result.Damage,$result.Poison,$result.Health,$result.Doom)
    for ($i=0; $i -lt 4; $i++) {
        if ([Math]::Abs($actual[$i] - $case[$i+5]) -gt .0001) { throw "血条范围异常 $case" }
    }
}
$healthLayout = $mod.GetType('SpireSelect.Combat.HealthLayout', $true)
# 原版容器高 16，数字始终位于整条中央，状态行与下方描边之间至少留 4 像素。
foreach ($width in 16,80,144,168,210,232,320) {
    $track = [Activator]::CreateInstance($healthLayout, [object[]]@([float]$width, [float]16))
    if ($track.CenterX -ne $width / 2 -or $track.CenterY -ne 8 -or
        $track.Top + $track.Bottom -ne 2 * $track.CenterY -or $track.Bottom - $track.Top -lt 20 -or
        $track.PowerTop -lt $track.Bottom + 6 -or $track.TextWidth -ne [Math]::Max(0,$width - 22)) {
        throw "血条数字居中、边距或状态行位置异常 $width"
    }
}
if ($bands::IntentWidth(0) -ne 64) { throw '无数字意图应沿用原宽度' }
foreach ($width in 12,22,45,61,81,122,300) {
    $slot = $bands::IntentWidth($width)
    if ($slot -lt 80 -or $slot -gt 144 -or $slot - 61 -lt [Math]::Min(83,$width)) {
        throw "意图数字与图标间距异常 $width"
    }
}
Write-Host '战斗状态 8 组血条、7 组血条布局和 8 组意图宽度检查通过。'

# Verify the four postfix targets and the fields Harmony injects from each original instance.
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$patch = $mod.GetType('SpireSelect.Combat.BannerPatch', $true)
$targets = @{ Start='Combat.NCombatStartBanner'; Player='Combat.NPlayerTurnBanner'; Enemy='Combat.NEnemyTurnBanner'; Act='NActBanner' }
foreach ($name in $targets.Keys) {
    $method = $patch.GetMethod($name, [Reflection.BindingFlags]'NonPublic,Static')
    $target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($method)
    $type = $game.GetType("MegaCrit.Sts2.Core.Nodes.$($targets[$name])", $true)
    if ($target.declaringType -ne $type -or $target.methodName -cne '_Ready' -or
        !$type.GetMethod('_Ready', [Reflection.BindingFlags]'Public,Instance,DeclaredOnly') -or
        $method.GetParameters()[0].ParameterType -ne $type -or !$method.IsDefined([HarmonyLib.HarmonyPostfix],$false)) {
        throw "横幅入口不匹配 $name"
    }
    foreach ($arg in $method.GetParameters() | Select-Object -Skip 1) {
        $field = $type.GetField($arg.Name.Substring(3), [Reflection.BindingFlags]'NonPublic,Instance,DeclaredOnly')
        if (!$field -or $field.FieldType -ne $arg.ParameterType) { throw "横幅字段不匹配 $name $arg" }
    }
}
$kind = $mod.GetType('SpireSelect.Combat.BannerKind',$true)
$caption = $mod.GetType('SpireSelect.Combat.BannerCaption',$true)
foreach ($case in @('Start','战斗开始',0,$true,'','BATTLE START'),@('Enemy','敌方回合',0,$true,'','ENEMY TURN'),
    @('Player','玩家回合',1,$true,'','PLAYER TURN'),@('Player','额外回合',123,$true,'','EXTRA TURN'),
    @('Player','Extra Turn',8,$false,'',''),@('Act','密林',1,$true,'OVERGROWTH','OVERGROWTH'),
    @('Act','第三方阶段',11,$true,'CUSTOM',''),@('Act','Hive',2,$false,'HIVE','')) {
    $info = [Activator]::CreateInstance($caption,[object[]]@([Enum]::Parse($kind,$case[0]),$case[1],$case[2],$case[3],$case[4]))
    if ($case[0] -eq 'Act') {
        if ([Math]::Abs($info.Backdrop.A - .966) -gt .001 -or $info.TitleOutline -ne 0) { throw '阶段标题样式被战斗播报覆盖' }
    } elseif ([Math]::Abs($info.Backdrop.A - .35) -gt .001 -or $info.TitleOutline -ne 2) {
        throw "战斗播报底板或文字描边异常 $case"
    }
    if ($info.Subtitle -cne $case[5] -or $info.Title -cne $case[1] -or $info.Number -ne $case[2]) { throw "横幅标题异常 $case" }
}
$bannerLayout = $mod.GetType('SpireSelect.Combat.BannerLayout',$true)
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $screen = [Godot.Vector2]::new($size[0],$size[1])
    $battle = $bannerLayout::Fit($screen,$false)
    $act = $bannerLayout::Fit($screen,$true)
    if ($act.Center -ne $screen / 2 -or $battle.Center.X -ne $act.Center.X -or $battle.Scale -le 0 -or
        $battle.Center.X -lt 516 * $battle.Scale -or $battle.Center.Y -lt 157 * $battle.Scale -or
        $battle.Center.Y + 73 * $battle.Scale -gt $screen.Y * .4 -or $act.Center.Y -lt 134 * $act.Scale) {
        throw "横幅超出显示区域 $size"
    }
}
$icons = $mod.GetManifestResourceStream('combat-banners.png')
try {
    if (!$icons -or (Get-FileHash -InputStream $icons).Hash -ne (Get-FileHash "$root/assets/ui/combat-banners.png").Hash) {
        throw '战斗横幅图标未正确嵌入'
    }
} finally { if ($icons) { $icons.Dispose() } }
Write-Host '4 个横幅入口、8 组标题、多种窗口的横幅位置和图标资源检查通过。'

# 原版在 _Ready 中定位菜单并创建说明，必须提前给出最终尺寸。
$popup = $game.GetType('MegaCrit.Sts2.Core.Nodes.Potions.NPotionPopup',$true)
$menu = $mod.GetType('SpireSelect.Combat.PotionMenuPatch',$true)
$before = $menu.GetMethod('Before',[Reflection.BindingFlags]'Static,NonPublic')
$entry = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($menu)
if ($entry.declaringType -ne $popup -or $entry.methodName -cne '_Ready' -or
    !$popup.GetMethod('_Ready',[Reflection.BindingFlags]'Public,Instance,DeclaredOnly') -or
    !$before.IsDefined([HarmonyLib.HarmonyPrefix],$false) -or $before.GetParameters()[0].ParameterType -ne $popup -or
    $before.ReturnType -ne [void]) { throw '药水菜单接入时机或签名错误' }
$menuLayout = $mod.GetType('SpireSelect.Combat.PotionMenuLayout',$true)
$use = $menuLayout::Use
$drop = $menuLayout::Discard
$tips = $menuLayout::Tips
$box = $menuLayout::Size
if ($use.Size -ne [Godot.Vector2]::new(160,60) -or $drop.Size -ne $use.Size -or
    $drop.Position.Y - $use.End.Y -ne 5 -or $use.GetCenter().X -ne $box.X/2 -or
    $drop.GetCenter().X -ne $box.X/2 -or $tips.End.X - $box.X -ne 12 -or $tips.Position.X -ne -12 -or
    $tips.Position.Y -ne $use.Position.Y -or $tips.End.Y -ne $drop.End.Y) { throw '药水按钮与提示框间距异常' }
foreach ($dy in -25..0) {
    foreach ($row in $use,$drop) {
        if ($row.Position.Y + $dy -lt 0 -or $row.End.Y + $dy -gt $box.Y -or
            $row.Position.X -lt 0 -or $row.End.X -gt $box.X) { throw "药水菜单展开时点击范围越界 $dy" }
    }
}
$display = $mod.GetType('SpireSelect.Combat.PotionButtonDisplay',$true)
foreach ($captionText in '饮用','扔出','丢弃','Drink','Throw','Discard') {
    foreach ($mask in 0..15) {
        $enabled = [bool]($mask -band 1)
        $directional = [bool]($mask -band 2)
        $focused = [bool]($mask -band 4)
        $hovered = [bool]($mask -band 8)
        $state = $display::Read($captionText,$enabled,$directional,$focused,$hovered)
        $hot = $mask -in 7,9,13,15
        if ($state.Caption -cne $captionText -or $state.Enabled -ne $enabled -or $state.Hot -ne $hot) {
            throw "药水按钮文字或高亮异常 $captionText $mask"
        }
    }
}
Write-Host '药水菜单入口、提示框位置、26 个动画位置与 96 组按钮状态检查通过。'

$hud = $mod.GetType('SpireSelect.Combat.CharacterHudLayout',$true)
foreach ($side in 128,144,160) {
    $size = [Godot.Vector2]::new($side,$side)
    $plate = $hud::Stars($size)
    $local = [Godot.Rect2]::new([Godot.Vector2]::Zero,$plate.Size)
    if ($plate.Position.X -lt $side/2 + 85 -or $plate.GetCenter().Y -ne $side/2 - 5 -or
        !$local.Encloses($hud::Icon) -or !$local.Encloses($hud::Count) -or $hud::Icon.Intersects($hud::Count) -or
        $hud::Icon.GetCenter().Y -ne $hud::Count.GetCenter().Y) { throw "辉星布局异常 $side" }
}
foreach ($value in '0','3','12','99','100','108','999','2147483647') {
    $expected = $value.Length -gt 2 ? 24 : 36
    if ($hud::StarFontSize($value) -ne $expected) { throw "辉星字号异常 $value" }
}
Write-Host '辉星计数器 3 组布局、8 组字号检查通过。'

$orbType = $game.GetType('MegaCrit.Sts2.Core.Nodes.Orbs.NOrb',$true)
$orbMethod = $mod.GetType('SpireSelect.Combat.StatusPatch',$true).GetMethod('Orb',[Reflection.BindingFlags]'Static,NonPublic')
$orbTarget = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($orbMethod)
if ($orbTarget.declaringType -ne $orbType -or $orbTarget.methodName -cne '_Ready' -or
    !$orbType.GetMethod('_Ready',[Reflection.BindingFlags]'Public,Instance,DeclaredOnly') -or
    !$orbMethod.IsDefined([HarmonyLib.HarmonyPostfix],$false) -or $orbMethod.GetParameters()[0].ParameterType -ne $orbType) {
    throw '充能球显示入口不匹配'
}
# 原版球槽弧线，分别检查本机与队友，包含满槽和双行数字。
foreach ($remote in $false,$true) {
    foreach ($capacity in 1..10) {
        $radius = (225 + 75 * ($capacity - 3) / 7) * ($remote ? .75 : 1)
        $factor = $remote ? 1 : .85
        $zoom = $hud::OrbScale($capacity,!$remote)
        $single = $hud::OrbAmount($false,$false,$zoom)
        $upper = $hud::OrbAmount($false,$true,$zoom)
        $lower = $hud::OrbAmount($true,$true,$zoom)
        if ($single -ne $hud::OrbAmount($true,$false,$zoom) -or $single -ne $lower -or $upper.End.Y -gt $lower.Position.Y -or
            $upper.GetCenter().X -ne $lower.GetCenter().X -or $single.Size.X -lt 33 -or ($capacity -le 5 -and $zoom -ne 1)) {
            throw '充能球单行或双行数字位置异常'
        }
        $boxes = @()
        for ($i=0; $i -lt $capacity; $i++) {
            $angle = (-150 + 125 * $i / [Math]::Max(1,$capacity-1)) * [Math]::PI / 180
            $center = [Godot.Vector2]::new(-[Math]::Cos($angle)*$radius,[Math]::Sin($angle)*$radius)
            $box = [Godot.Rect2]::new($center+$upper.Position*[float]$factor,($lower.End-$upper.Position)*[float]$factor)
            foreach ($other in $boxes) { if ($box.Grow(2).Intersects($other.Grow(2))) { throw "双行数字可能相交 remote=$remote count=$capacity" } }
            $boxes += $box
        }
    }
}
Write-Host '充能球入口、单行切换、黑暗球双行及 20 组槽位检查通过。'
