#requires -Version 7.5
param([string]$Sts2Dir = $env:STS2_DIR)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $Sts2Dir 'data_sts2_windows_x86_64'
foreach ($dll in 'GodotSharp','sts2','0Harmony') {
    [void][Reflection.Assembly]::LoadFrom("$data/$dll.dll")
}
$mod = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/build/dotnet/bin/Endfield-UI/release/Endfield-UI.dll"))
# 只解析声明，不安装补丁，也不创建游戏对象。
$count = 0
foreach ($type in $mod.GetTypes()) {
    if (!$type.IsDefined([HarmonyLib.HarmonyPatch], $false)) { continue }
    $classInfo = [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromType($type)
    $before = $count
    $states = @{}
    foreach ($method in $type.GetMethods('Static,Public,NonPublic,DeclaredOnly')) {
        if ($method.Name -cnotin 'Prefix','Postfix' -and
            !$method.IsDefined([HarmonyLib.HarmonyPrefix], $false) -and
            !$method.IsDefined([HarmonyLib.HarmonyPostfix], $false)) { continue }
        $info = [HarmonyLib.HarmonyMethodExtensions]::Merge($classInfo, [HarmonyLib.HarmonyMethodExtensions]::GetMergedFromMethod($method))
        $name = "$($type.Name).$($method.Name) → $($info.declaringType.Name).$($info.methodName)"
        if (!$info.declaringType -or !$info.methodName -or ($null -ne $info.methodType -and $info.methodType -ne [HarmonyLib.MethodType]::Normal)) {
            throw "未支持的补丁目标 $name"
        }
        $target = [HarmonyLib.AccessTools]::DeclaredMethod($info.declaringType, $info.methodName, $info.argumentTypes, $null)
        if (!$target) { throw "找不到补丁目标 $name" }
        $argsList = $target.GetParameters()
        foreach ($param in $method.GetParameters()) {
            if ($param.Name -ceq '__state') {
                $state = $param.ParameterType
                if ($state.IsByRef) { $state = $state.GetElementType() }
                if ($states[$target] -and $states[$target] -ne $state) { throw "补丁状态类型不一致 $name" }
                $states[$target] = $state
                continue
            }
            $actual = switch -Regex ($param.Name) {
                '^___(.+)$' { [HarmonyLib.AccessTools]::Field($target.DeclaringType, $Matches[1]).FieldType }
                '^__instance$' { if (!$target.IsStatic) { $target.DeclaringType } }
                '^__result$' { $target.ReturnType }
                '^__(\d+)$' { $argsList[[int]$Matches[1]].ParameterType }
                default { ($argsList | Where-Object Name -CEQ $param.Name).ParameterType }
            }
            $expected = $param.ParameterType
            if ($expected.IsByRef) { $expected = $expected.GetElementType() }
            if ($actual -and $actual.IsByRef) { $actual = $actual.GetElementType() }
            if (!$actual -or !$expected.IsAssignableFrom($actual)) { throw "补丁参数不匹配 $name $param ($actual)" }
        }
        $count++
    }
    if ($before -eq $count) { throw "未检查到补丁方法 $type" }
}
if (!$count) { throw '未找到任何补丁。' }
Write-Output "通过 $count 个 Harmony 前置和后置补丁的目标与参数检查"
