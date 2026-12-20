#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
[void][Reflection.Assembly]::LoadFrom("$Sts2Dir/data_sts2_windows_x86_64/GodotSharp.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$theme = $mod.GetType('SpireSelect.UiTheme', $true)
$shop = $mod.GetType('SpireSelect.Shops.ShopPaint', $true)
$flags = [Reflection.BindingFlags]'NonPublic,Static'

# 只访问托管色值与像素转换，不创建需要游戏引擎的字体和纹理。
function Get-RelativeLuminance([Godot.Color]$color) {
    $linear = $color.SrgbToLinear()
    return 0.2126 * $linear.R + 0.7152 * $linear.G + 0.0722 * $linear.B
}
function Assert-Contrast([Godot.Color]$ink, [Godot.Color]$background) {
    $a = Get-RelativeLuminance $ink
    $b = Get-RelativeLuminance $background
    $ratio = ([Math]::Max($a, $b) + 0.05) / ([Math]::Min($a, $b) + 0.05)
    if ($ratio -lt 4.5) { throw "文字与背景对比度不足 $($ink.ToHtml()) / $($background.ToHtml()) = $ratio" }
}

if ((Get-RelativeLuminance $theme::PageBase) -gt 0.05) { throw '石墨灰背景过亮' }
$previous = 0
foreach ($surface in $theme::Recess, $theme::Sheet, $theme::Chip, $theme::Raised) {
    $level = Get-RelativeLuminance $surface
    if ($level -le $previous -or $level -gt 0.70) { throw '浅色面板失去层次或过亮' }
    $previous = $level
}
function Assert-ThemeContrast {
    Assert-Contrast $theme::PageText $theme::PageBase
    Assert-Contrast $theme::PageText $theme::PageTile
    Assert-Contrast $theme::PageMuted $theme::PageBase
    Assert-Contrast $theme::Ink $theme::PanelYellow
    Assert-Contrast $theme::Ink $theme::CardPaper
    $cardText = Get-Content -LiteralPath "$root/src/Cards/CardLayout.cs" -Raw
    foreach ($match in [regex]::Matches($cardText, '\[color=#([0-9a-f]{6})\]')) {
        Assert-Contrast ([Godot.Color]::new($match.Groups[1].Value)) $theme::CardPaper
    }

    $price = $shop.GetMethod('PriceColor', $flags)
    foreach ($highlight in $false, $true) {
        $background = $highlight ? $theme::Yellow : $theme::PageBase
        $regular = $price.Invoke($null, @($false, $highlight))
        $poor = $price.Invoke($null, @($true, $highlight))
        Assert-Contrast $regular $background
        Assert-Contrast $poor $background
        if ($poor -eq $regular -or $poor.R -le $poor.G) { throw '金币不足时价格应标红' }
    }

    foreach ($surface in $theme::Recess, $theme::Sheet, $theme::Chip, $theme::Raised) {
        Assert-Contrast $theme::Ink $surface
        Assert-Contrast $theme::Muted $surface
    }
    Assert-Contrast $theme::Chip $theme::Bar
}

# 只读写本次检查私有的临时文件，不读取游戏设置或真实偏好。
$preference = $mod.GetType('SpireSelect.ThemePreference', $true)
$load = $preference.GetMethod('LoadFrom', $flags)
$path = Join-Path "$root/build" "theme-$([guid]::NewGuid()).tmp"
try {
    $load.Invoke($null, @([string]$path))
    if ($preference::IsLight) { throw '首次运行未默认使用深色' }
    foreach ($light in $true, $false, $true, $false) {
        $preference::Toggle($path)
        $stored = $light ? 'light' : 'dark'
        if ($preference::IsLight -ne $light -or [IO.File]::ReadAllText($path) -cne $stored) { throw '切换后未保留本次选择' }
        $load.Invoke($null, @([string]$path))
        if ($preference::IsLight -ne $light) { throw '重新加载主题与上次选择不一致' }
        $values = @($theme::PageBase, $theme::PageText, $theme::Sheet, $theme::Chip, $theme::PanelYellow, $theme::CardPaper)
        $expected = $light ? 'f4f4f2,161616,f4f4f2,dfdfdc,fffa00,f4f4f2' : '303334,e7e7df,c4c8c6,cdd1ce,dcd936,e2e4df'
        if (($values.ToHtml($false) -join ',') -ne $expected) { throw "主题色与基准不符 $stored" }
        Assert-ThemeContrast
    }
    [IO.File]::WriteAllText($path,'light')
    $load.Invoke($null, @([string]$path))
    [IO.File]::WriteAllText($path,'invalid')
    $load.Invoke($null, @([string]$path))
    if ($preference::IsLight) { throw '主题设置损坏时应回退到深色' }
} finally {
    [IO.File]::Delete($path)
    [IO.File]::Delete("$path.tmp")
}

# 模拟升级。旧偏好只读，新偏好写入后优先使用。
$dir = [IO.Directory]::CreateDirectory("$root/build/theme-$([guid]::NewGuid())").FullName
$preferred = $preference.GetMethod('PreferredPath', $flags)
$legacy = Join-Path $dir 'SpireSelect.theme'
$current = Join-Path $dir 'Endfield-UI.theme'
try {
    [IO.File]::WriteAllText($legacy,'light')
    $load.Invoke($null, @($preferred.Invoke($null, @([string]$dir))))
    if (!$preference::IsLight) { throw '没有继承测试版主题' }
    $preference::Toggle($current)
    $load.Invoke($null, @($preferred.Invoke($null, @([string]$dir))))
    if ($preference::IsLight -or [IO.File]::ReadAllText($legacy) -cne 'light') { throw '主题升级未隔离旧偏好' }
} finally {
    foreach ($file in $legacy,$current,"$current.tmp") { [IO.File]::Delete($file) }
    [IO.Directory]::Delete($dir)
}

$mask = $theme.GetMethod('LineMask', $flags).Invoke($null, (,[byte[]](0, 127, 255)))
if (($mask -join ',') -ne '255,255,255,128,255,0') { throw '尖塔线稿覆盖率或底色透明度异常' }
foreach ($file in 'MainMenu/MenuArt', 'Shops/ShopPaint', 'Maps/MapPaint') {
    $paint = Get-Content -LiteralPath "$root/src/$file.cs" -Raw
    if ($paint -notmatch 'DrawRect\(.*?, PageBase\);') { throw "$file 未使用主题底板" }
}
