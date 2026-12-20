#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
$fit = $mod.GetType('SpireSelect.TextFit',$true).GetMethod('Line').MakeGenericMethod([int])
# 用确定的字素宽度检查排版决策。实际字宽由 Godot 在绘制时提供。
$measure = [Func[int,string,int,float]]{
    param($font,$text,$size)
    $script:calls++
    return [Globalization.StringInfo]::ParseCombiningCharacters($text).Length * $size
}
function Measure-Line([string]$text,[float]$width,[int]$size) {
    $script:calls = 0
    $fit.Invoke($null,@($text,$width,$size,0,$measure))
}
foreach ($label in '铁甲战士','THE IRONCLAD','99999/99999','0','???','未解锁','⚔️','👩‍🚀','é','测试玩家 · Alpha') {
    $length = [Globalization.StringInfo]::ParseCombiningCharacters($label).Length
    foreach ($size in 9,11,12,24,76,114) {
        foreach ($goal in 11,15,23,55,114) {
            $line = Measure-Line $label ($goal*$length) $size
            if ($line.Item1 -cne $label -or $line.Item2 -ne [Math]::Min($goal,$size) -or
                ($size -le $goal -and $calls -ne 1) -or $calls -gt 9) { throw "字号或测量次数异常 $label / $goal / $size" }
        }
    }
}
foreach ($name in '未解锁的第三方角色名称','Player with a long name','👩‍🚀é测试玩家',('A'*4096)) {
    $line = Measure-Line $name 33 114
    $offsets = [Globalization.StringInfo]::ParseCombiningCharacters($name)
    if ($line.Item1 -cne ($name.Substring(0,$offsets[2])+'…') -or $line.Item2 -ne 11 -or $calls -gt 16) {
        throw "超长文本没有按字素截断或测量次数超限 $calls"
    }
}
if ((Measure-Line '测试' 11 20).Item1 -cne '…' -or (Measure-Line '字' 10 20).Item1 -or
    (Measure-Line 'Test' 0 12).Item1 -or (Measure-Line 'Test' -1 12).Item1 -or
    (Measure-Line '' 300 14).Item1 -or (Measure-Line '  ' 300 14).Item1) { throw '空白或无可用空间时绘制越界' }
Write-Output '中英文、动态数值、极长名字、组合字符、空白和字号测量次数检查通过。'
