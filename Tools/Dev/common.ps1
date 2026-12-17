# Shared paths for the BorderCheck dev scripts. Dot-source it: . "$PSScriptRoot\common.ps1"
$BcRoot = (Resolve-Path "$PSScriptRoot\..\..").Path
$BcPackage = "com.arbisolapps.bordercheck"
$BcActivity = "$BcPackage/com.unity3d.player.UnityPlayerActivity"
$BcDeviceOut = Join-Path $BcRoot "Builds\Device"
New-Item -ItemType Directory -Force $BcDeviceOut | Out-Null

function Get-BcAdb {
    # Order: BC_ADB environment variable, adb on PATH, then the adb inside the project's Unity editor.
    if ($env:BC_ADB -and (Test-Path $env:BC_ADB)) { return $env:BC_ADB }
    $onPath = Get-Command adb -ErrorAction SilentlyContinue
    if ($onPath) { return $onPath.Source }
    $version = ((Get-Content (Join-Path $BcRoot "ProjectSettings\ProjectVersion.txt") | Select-String "m_EditorVersion: (.+)").Matches[0].Groups[1].Value).Trim()
    $tail = "Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
    foreach ($editors in @("C:\Program Files\Unity\Hub\Editor", "D:\Unity\Editors", "C:\Unity\Editors")) {
        $candidate = Join-Path $editors "$version\$tail"
        if (Test-Path $candidate) { return $candidate }
    }
    throw "adb not found. Set BC_ADB to the full path of adb.exe."
}
$adb = Get-BcAdb

function Start-BcApp([string]$UnityArgs) {
    & $adb shell am force-stop $BcPackage
    & $adb logcat -c
    & $adb shell am start -n $BcActivity -e unity "'$UnityArgs'" | Out-Null
}
