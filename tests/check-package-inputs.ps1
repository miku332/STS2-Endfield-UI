#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$path = "$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"
[xml]$project = Get-Content -LiteralPath "$root/src/Endfield-UI.csproj" -Raw
$manifest = Get-Content -LiteralPath "$root/src/Endfield-UI.json" -Raw | ConvertFrom-Json
$bytes = [IO.File]::ReadAllBytes($path)
$mod = [Reflection.Assembly]::Load($bytes)
if ($manifest.id -cne 'Endfield-UI' -or $manifest.name -cne 'STS2 Endfield UI' -or
    $manifest.author -cne 'Mistline' -or $manifest.id -cne [IO.Path]::GetFileNameWithoutExtension($path)) {
    throw '发布名称、作者或模组 ID 与 DLL 文件名不一致'
}
if ($mod.GetName().Version.ToString(3) -cne $manifest.version -or $manifest.id -cne $mod.GetName().Name -or
    $manifest.affects_gameplay -or !$manifest.has_dll -or $manifest.has_pck) { throw 'DLL 和外观模组清单不一致' }

# 调试目录位于 DLL 内。即使没有打包 PDB，也要阻止本机路径进入交付物。
$stream = [IO.MemoryStream]::new($bytes, $false)
$reader = [Reflection.PortableExecutable.PEReader]::new($stream)
try {
    foreach ($entry in $reader.ReadDebugDirectory()) {
        if ($entry.Type -ne 'CodeView') { continue }
        $pdb = $reader.ReadCodeViewDebugDirectoryData($entry).Path.Replace('\','/')
        if ($pdb -cne 'Endfield-UI.pdb' -and !$pdb.StartsWith('/_/')) { throw 'DLL 调试信息包含未映射的路径' }
    }
} finally { $reader.Dispose(); $stream.Dispose() }

# 发布前复核过的独立资源。替换素材时先复查来源和许可，再更新指纹。
$approved = @{
    'Saira.ttf' = '9D050FC5A01C85F74C4257C207D50B55D1E40C37308C642F974A2C5003231DDE'
    'combat-banners.png' = '552F4A4259FDF725197AA35A7E0A8D8B9E4D334B99B8369080D91CFD478EA8A0'
    'network-link.png' = '356117028CFB28DD51F3A1DA1B14BF7402DB78E54ABFD2CD6E319F9F50823D89'
    'spire.png' = 'DAA4DF95EC6BC34AABE832710A515589FC8E09A4B7825EB7FF78ED691572E75C'
}
$licenses = @{
    'LICENSE' = '3972DC9744F6499F0F9B2DBF76696F2AE7AD8AF9B23DDE66D6AF86C9DFB36986'
    'assets/fonts/Saira-OFL.txt' = '8499AB510B386D6D09B83E356D435DD46692D4261B18D7FC0A6162815FCC491F'
}
foreach ($file in $licenses.Keys) {
    $content = [IO.File]::ReadAllText("$root/$file").Replace("`r`n", "`n")
    $digest = [Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($content))
    if ([Convert]::ToHexString($digest) -cne $licenses[$file]) { throw "许可文件已变更，请复核 $file" }
}
$resources = $project.SelectNodes('/Project/ItemGroup/EmbeddedResource')
if ($resources.Count -ne $approved.Count -or $resources.Count -ne $mod.GetManifestResourceNames().Length) { throw '内嵌资源数量不符' }
foreach ($item in $resources) {
    $asset = Join-Path "$root/src" $item.Include
    if ((Get-FileHash -LiteralPath $asset).Hash -cne $approved[$item.LogicalName]) {
        throw "资源未登记或已变更，请复核 $($item.LogicalName)"
    }
    $source = $mod.GetManifestResourceStream($item.LogicalName)
    if (!$source) { throw "缺少资源 $($item.LogicalName)" }
    try {
        if ((Get-FileHash -InputStream $source).Hash -ne (Get-FileHash -LiteralPath $asset).Hash) {
            throw "内嵌资源与源文件不一致 $($item.LogicalName)"
        }
    } finally { $source.Dispose() }
}
Write-Host "版本 $($manifest.version) 与清单一致，调试路径和 $($resources.Count) 项内嵌资源检查通过。"
