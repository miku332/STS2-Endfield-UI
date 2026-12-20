#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

# 只报告文件与规则，避免把命中的敏感内容再次写进检查日志。
$patterns = [ordered]@{
    LocalPath = '(?i)(?<![a-z])[a-z]:[\\/]|/(?:Users|home)/[^/\s]+/|\\\\[^\\\s]+\\Users\\'
    Email = '(?i)[\w.+-]+@[\w.-]+\.[a-z]{2,}'
    PrivateKey = '-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY-----'
    TokenFormat = '\b(?:gh[pousr]_[a-zA-Z0-9]{30,}|github_pat_[a-zA-Z0-9_]{30,}|AKIA[A-Z0-9]{16}|sk-[a-zA-Z0-9_-]{32,})'
    Credential = '(?i)\b(?:password|api_?key|client_?secret|access_?token)\b\s*[:=]\s*["''][^"'']{8,}["'']'
    SteamId = '(?<!\d)7656119\d{10}(?!\d)'
}
$files = Get-ChildItem -LiteralPath "$root/src","$root/tests","$root/tools" -Recurse -File |
    Where-Object { $_.Extension -in '.cs','.csproj','.json','.ps1' }
foreach ($file in $files) {
    $text = Get-Content -LiteralPath $file.FullName -Raw
    foreach ($rule in $patterns.Keys) {
        if ($text -cmatch $patterns[$rule]) { throw "请复查 $($file.Name) ($rule)" }
    }
    if ($file.Extension -eq '.cs' -and $text -match '(?s)GD\.(?:Print\w*|PushWarning|PushError)\s*\([^;]*?(?:\.Message\b|\{(?:e|ex|error|exception)(?:\}|\.ToString\()|\.NetId\b|\.PlayerName\b|GetUserDataDir\()') {
        throw "请复查日志输出 $($file.Name)"
    }
}
Write-Host "已检查 $($files.Count) 个源码、清单和脚本文件。"
