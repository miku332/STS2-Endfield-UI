#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))

# 验证实际使用的清理栈。这里只注册托管回调，不创建游戏节点。
$restore = [Activator]::CreateInstance($mod.GetType('SpireSelect.Restore', $true))
$order = [Collections.Generic.List[int]]::new()
for ($i = 0; $i -lt 1000; $i++) {
    $order.Clear()
    $restore.Remember([Action]{ $order.Add(1) })
    $restore.Remember([Action]{ $order.Add(2) })
    $restore.Dispose()
    $restore.Dispose()
    if (($order -join ',') -cne '2,1') { throw "第 $i 轮恢复顺序或次数错误" }
}

# 跨文件的 partial 类共用同一组订阅。静态检查只核对声明，实际退出时机仍需实测。
$balance = [Collections.Generic.Dictionary[string,int]]::new([StringComparer]::Ordinal)
$count = 0
foreach ($file in Get-ChildItem -LiteralPath "$root/src" -Filter '*.cs' -Recurse -File) {
    $text = Get-Content -Raw -LiteralPath $file.FullName
    $owner = $file.BaseName
    foreach ($match in [regex]::Matches($text, '\bpartial class (\w+)|\b(\w+\.(?:ProcessFrame|FramePreDraw))\s*([+-])=\s*([^;\)]+)')) {
        if ($match.Groups[1].Success) { $owner = $match.Groups[1].Value; continue }
        $handler = $match.Groups[4].Value.Trim()
        if ($handler -cnotmatch '^\w+$') { throw "帧事件需使用可解绑的回调 $($file.Name) $handler" }
        $key = "$($file.Directory.Name)/$owner $($match.Groups[2].Value) $handler"
        if (!$balance.ContainsKey($key)) { $balance[$key] = 0 }
        if ($match.Groups[3].Value -eq '+') { $balance[$key]++; $count++ } else { $balance[$key]-- }
    }
}
if (!$count) { throw '没有检查到帧事件' }
foreach ($key in $balance.Keys) {
    if ($balance[$key] -ne 0) { throw "帧事件订阅与解绑不匹配 $key" }
}
Write-Host "已核对 $count 处帧事件订阅与解绑，1000 轮逆序恢复和重复释放通过。"
