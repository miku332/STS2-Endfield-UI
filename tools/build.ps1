param([string]$Sts2Dir = $env:STS2_DIR, [switch]$Package, [switch]$Check)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$Sts2Dir) { throw '请通过 -Sts2Dir 或 STS2_DIR 指定游戏安装目录。' }
foreach ($dll in 'sts2','GodotSharp','0Harmony') {
    if (!(Test-Path -LiteralPath (Join-Path $Sts2Dir "data_sts2_windows_x86_64/$dll.dll"))) {
        throw "找不到 $dll.dll，请检查游戏安装目录。"
    }
}
$build = Join-Path $root 'build'
$manifest = Join-Path $root 'src/Endfield-UI.json'
$mod = Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
dotnet build (Join-Path $root 'src/Endfield-UI.csproj') -c Release --artifacts-path "$build/dotnet" "-p:Sts2Dir=$Sts2Dir" --nologo
if ($LASTEXITCODE -ne 0) { throw '编译失败，保留上次安装包。' }
if ($Check) {
    $tests = @(Get-ChildItem -LiteralPath "$root/tests" -File -Filter 'check-*.ps1' | Sort-Object Name)
    if (!$tests.Count) { throw '未找到检查脚本，保留上次安装包。' }
    # 每项检查独立加载本次编译的程序集，避免类型和环境相互干扰。
    $failed = foreach ($test in $tests) {
        $result = & pwsh -NoProfile -NonInteractive -File $test.FullName -Sts2Dir $Sts2Dir 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "$($test.Name)`n$($result -join "`n")"
            $test.Name
        } else { Write-Host "通过 $($test.Name)" }
    }
    if ($failed) { throw "检查失败，保留上次安装包。$($failed -join '、')" }
    Write-Output "$($tests.Count) 项检查全部通过。"
}
if (!$Package) { return }

# 只将清单中的文件写入压缩包，隔离本机资料、安装目录和调试产物。
$files = [ordered]@{
    'Endfield-UI.dll' = "$build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"
    'Endfield-UI.json' = $manifest
    'LICENSE.txt' = "$root/LICENSE"
    'THIRD-PARTY-NOTICES.md' = "$root/THIRD-PARTY-NOTICES.md"
    'Saira-OFL.txt' = "$root/assets/fonts/Saira-OFL.txt"
}
$assembly = [Reflection.AssemblyName]::GetAssemblyName($files['Endfield-UI.dll'])
$version = $assembly.Version.ToString(3)
if ($assembly.Name -cne $mod.id -or $mod.name -cne 'STS2 Endfield UI' -or $mod.author -cne 'Mistline' -or
    $version -ne $mod.version -or $mod.id -cne 'Endfield-UI' -or !$mod.has_dll -or $mod.has_pck -or $mod.affects_gameplay) {
    throw '程序集与模组清单不一致。'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$packageName = "STS2-Endfield-UI-v$version.zip"
$candidate = Join-Path $build $packageName
$zip = [IO.Compression.ZipArchive]::new([IO.File]::Create($candidate), 'Create')
try {
    foreach ($name in $files.Keys) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $files[$name], "Endfield-UI/$name") | Out-Null
    }
} finally { $zip.Dispose() }
$zip = [IO.Compression.ZipFile]::OpenRead($candidate)
try {
    if ($zip.Entries.Count -ne $files.Count) { throw '安装包文件数量异常。' }
    foreach ($name in $files.Keys) {
        $stream = $zip.GetEntry("Endfield-UI/$name").Open()
        try {
            if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $files[$name]).Hash) {
                throw "压缩包校验失败 $name"
            }
        } finally { $stream.Dispose() }
    }
} finally { $zip.Dispose() }
$dist = New-Item -ItemType Directory -Path "$root/dist" -Force
Copy-Item -LiteralPath $candidate -Destination $dist.FullName
Write-Output "已生成 dist/$packageName ($version)"
