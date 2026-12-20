#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/0Harmony.dll")
$game = [Reflection.Assembly]::LoadFrom("$data/sts2.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$ns = 'MegaCrit.Sts2.Core.Nodes.Screens.MainMenu'
$screen = $game.GetType("$ns.NCompendiumSubmenu", $true)
$stack = $game.GetType("$ns.NSubmenuStack", $true)
$base = $game.GetType("$ns.NSubmenu", $true)
$patch = $mod.GetType('SpireSelect.Modes.ModePatch', $true)
$target = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($patch)
$hook = $patch.GetMethod('Open', [Reflection.BindingFlags]'NonPublic,Static')
$push = $stack.GetMethod('Push', [type[]]@($base))
if ($target.declaringType -ne $stack -or $target.methodName -cne 'Push' -or !$push.GetMethodBody() -or
    !$hook.IsDefined([HarmonyLib.HarmonyPostfix],$false) -or $hook.GetParameters()[0].ParameterType -ne $base -or
    !$screen.IsSubclassOf($base) -or $screen.GetMethod('OnSubmenuOpened').DeclaringType -ne $screen -or
    !$mod.GetType('SpireSelect.Modes.CompendiumView',$true).GetConstructor([type[]]@($screen,[bool]))) {
    throw '百科入口或子菜单补丁与游戏版本不匹配'
}
foreach ($button in 'CardLibrary','RelicCollection','PotionLab','Bestiary','Statistics','RunHistory') {
    $name = '_' + $button.Substring(0,1).ToLowerInvariant() + $button.Substring(1) + 'Button'
    $type = if ($button -in 'Statistics','RunHistory') { 'NCompendiumBottomButton' } else { 'NShortSubmenuButton' }
    if ($screen.GetField($name,[Reflection.BindingFlags]'NonPublic,Instance').FieldType.FullName -cne "$ns.$type") {
        throw "百科按钮类型已改变 $button"
    }
}

$mode = $mod.GetType('SpireSelect.Modes.ModeLayout', $true)
$library = $mod.GetType('SpireSelect.Modes.CompendiumLayout', $true)
$art = [Godot.Vector2]::new(380,288)
$offset = [Godot.Vector2]::new(218,384)
$cases = 0
foreach ($size in (& "$PSScriptRoot/window-sizes.ps1")) {
    $w,$h = $size
    foreach ($cards in 3,4) {
        $menu = [Activator]::CreateInstance($mode, [object[]]@([float]$w,[float]$h,$cards))
        $page = $menu.Page
        foreach ($shortcuts in 1,2) {
            $layout = [Activator]::CreateInstance($library, [object[]]@($menu,$shortcuts))
            $total = $cards + $shortcuts
            if (!$menu.Footer.Encloses($layout.Back) -or
                [Math]::Abs($layout.Box(0,0).Position.X + $layout.Box($cards-1,0).End.X - $page.Width) -gt .01 -or
                [Math]::Abs($layout.Box($total-1,0).End.X - $menu.Left - 1824) -gt .01) {
                throw "图鉴未居中或快捷键未靠右 $size"
            }
            if ($w -eq 1920 -and $h -eq 1080 -and $cards -eq 4 -and $shortcuts -eq 2 -and
                (!$layout.Box(0,1).IsEqualApprox([Godot.Rect2]::new(158,341,380,483)) -or
                 !$layout.Box(4,0).IsEqualApprox([Godot.Rect2]::new(1264,992,273,72)))) {
                throw '百科入口偏离底栏方案设计稿'
            }
            for ($i=0; $i -lt $total; $i++) {
                $links = $layout.Neighbors($i)
                $first,$last = if ($i -lt $cards) { 0,($cards-1) } else { $cards,($total-1) }
                if ($links.Item1 -ne [Math]::Max($first,($i-1)) -or $links.Item2 -ne [Math]::Min($last,($i+1)) -or
                    ($i -lt $cards -and ($links.Item3 -ne $i -or $links.Item4 -lt $cards -or $links.Item4 -ge $total)) -or
                    ($i -ge $cards -and ($links.Item4 -ne $i -or $links.Item3 -ge $cards -or $links.Item3 -lt 0 -or
                        $layout.Neighbors($links.Item3).Item4 -ne $i))) { throw "手柄焦点无法往返 $cards / $shortcuts / $i" }
                foreach ($p in 0,.5,1) {
                    $box = $layout.Box($i,$p)
                    $hit = $page.ButtonBounds($box,$offset)
                    if (!(($hit.Position + $offset).IsEqualApprox($box.Position * $page.Scale)) -or
                        !$hit.Size.IsEqualApprox($box.Size * $page.Scale) -or $box.Intersects($layout.Back) -or
                        ($i -gt 0 -and $box.Intersects($layout.Box($i-1,1)))) { throw "百科点击范围错位 $size / $i" }
                    if ($i -lt $cards) {
                        $image = $mode::Artwork($box.Size.X,$p,$art)
                        $text = $library::Description($box,$image.End.Y)
                        if ($box.Position.Y -lt $page.Top + 310 -or $box.End.Y -gt $page.BarTop -or
                            [Math]::Abs($image.Size.Aspect() - $art.Aspect()) -gt .001 -or
                            $text.Size.Y -lt 43 -or $text.End.Y -gt $box.Size.Y - 12) { throw "图鉴插画或文字越界 $size" }
                    } elseif (!$menu.Footer.Encloses($box) -or $box.End.Y -gt $page.Height) { throw "快捷入口越界 $size" }
                    $cases++
                }
            }
        }
    }
}
Write-Output "百科大全检查通过，覆盖游戏接口、多种分辨率、4 种解锁组合、手柄焦点和 $cases 组按钮位置。"
