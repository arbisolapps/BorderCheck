param([switch]$NoInstall, [int]$Timeout = 1500, [string]$Serial = $env:BC_SERIAL, [string]$Extra = "")
# Installs Builds/Android/BorderCheck-dev.apk on the test phone, runs the -autoplay smoke test (two shifts,
# screenshots at every inspection step), waits for "[AutoPlay] done|FAILED" and pulls the screenshots to
# Builds/Device/autoplay. Build the APK first with the "BorderCheck/Build Android APK" menu command.
# -Serial (or the BC_SERIAL environment variable) picks the phone when several are connected; the Pixel 7's
# wireless serial changes per pairing, so read it from "adb devices". Never use the RMX3939 for test runs.
# -Extra adds launch arguments, e.g. -Extra "-mood nightstorm -weather rain -qualityTier low". A forced -mood is dry
# unless -weather is given too (the shift's own rain roll only runs without -mood).
. "$PSScriptRoot\common.ps1"
$pkg = $BcPackage
$out = Join-Path $BcDeviceOut "autoplay"
New-Item -ItemType Directory -Force $out | Out-Null
Get-ChildItem $out -Filter *.png | Remove-Item
$a = @(); if ($Serial) { $a = @("-s", $Serial) }
if (-not $NoInstall) {
    # Stop here if the install fails, or the run would test whatever build is already on the phone. A build signed
    # on another PC (a different debug key) gives INSTALL_FAILED_UPDATE_INCOMPATIBLE: uninstall first (wipes the save).
    $install = (& $adb @a install -r (Join-Path $BcRoot "Builds\Android\BorderCheck-dev.apk") 2>&1 | Out-String)
    if ($install -notmatch "Success") { Write-Error "Install failed, nothing was run: $($install.Trim())"; exit 1 }
}
& $adb @a shell am force-stop $pkg
for ($i = 0; $i -lt 10 -and (& $adb @a shell pidof $pkg); $i++) { & $adb @a shell am force-stop $pkg; Start-Sleep 1 }
& $adb @a shell "rm -f /sdcard/Android/data/$pkg/files/auto_*.png"
& $adb @a logcat -G 16M
& $adb @a logcat -c
& $adb @a shell input keyevent KEYCODE_WAKEUP
$stay = (& $adb @a shell settings get global stay_on_while_plugged_in).Trim()
& $adb @a shell svc power stayon usb
& $adb @a shell am start -S -n $BcActivity -e unity "'-autoplay $Extra'"
$t0 = Get-Date
do {
    Start-Sleep 5
    $log = & $adb @a logcat -d -s Unity
    $done = $log | Select-String "\[AutoPlay\] (done|FAILED)"
} until ($done -or ((Get-Date) - $t0).TotalSeconds -gt $Timeout)
& $adb @a shell settings put global stay_on_while_plugged_in $stay
"--- finished after $([int]((Get-Date) - $t0).TotalSeconds)s"
($log | Select-String "\[AutoPlay\]|\[BorderCheck\] Shift day|Exception|E Unity" | Where-Object { $_.Line -notmatch "Particle Velocity" } | ForEach-Object { $_.Line -replace '^.*?Unity\s+:\s', '' }) -join "`n"
& $adb @a pull "/sdcard/Android/data/$pkg/files/." "$out" 2>&1 | Select-Object -Last 1
Get-ChildItem $out -Filter auto_*.png -Recurse | Select-Object -ExpandProperty Name
