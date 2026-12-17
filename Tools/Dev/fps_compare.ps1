param([string]$Tier = "high")
# Cold-phone FPS: waits for thermal status 0, then 3 min in walk mode at the back of a car,
# cools again, then 3 min of the -showcase tour. Results in Builds\Device\fps_compare.txt.
. "$PSScriptRoot\common.ps1"
$tt = Join-Path $PSScriptRoot "tt.ps1"
$log = Join-Path $BcDeviceOut "fps_compare.txt"
function Get-Thermal { (& $adb shell dumpsys thermalservice | Select-String "Thermal Status: (\d)").Matches[0].Groups[1].Value }
function Wait-Cool { $t0 = Get-Date; while ((Get-Thermal) -gt 0 -and ((Get-Date) - $t0).TotalMinutes -lt 40) { Start-Sleep 60 }; "cooled to status $(Get-Thermal) after $([int]((Get-Date) - $t0).TotalMinutes) min" }
function Get-Fps { & $adb logcat -d -s Unity | Select-String "FPS avg ([\d.]+)" | ForEach-Object { [double]$_.Matches[0].Groups[1].Value } }
"tier $Tier" | Set-Content $log
& $adb shell am force-stop $BcPackage
Add-Content $log ("walk: " + (Wait-Cool))
# Lift the entry barrier, wait for the car, walk back to the window, then to the back of the car.
$seq = "swipe 600 600 1700 600; wait 900; tap 926 340; wait 8000; tap 1268 990; wait 10000; swipe 2200 500 700 500; wait 300; swipe 2200 500 700 500; wait 900; tap 310 566; wait 7000; tap 2230 690; wait 5000"
if ($Tier -ne "high") { Start-BcApp "-weather dry -qualityTier $Tier"; Start-Sleep 14; & $tt -Do $seq | Out-Null }
else { & $tt -Do "launch; $seq" | Out-Null }
& $adb logcat -c; Start-Sleep 180
$f = Get-Fps; Add-Content $log ("walk back-of-car 3 min: samples " + ($f -join ', ') + " | mean " + [math]::Round(($f | Measure-Object -Average).Average, 1) + " | thermal after " + (Get-Thermal))
& $tt -Do "shot fps_walk_$Tier" | Out-Null
& $adb shell am force-stop $BcPackage
Add-Content $log ("showcase: " + (Wait-Cool))
Start-BcApp "-showcase -weather dry -qualityTier $Tier"
Start-Sleep 210
$f = Get-Fps | Select-Object -Skip 1; Add-Content $log ("showcase 3 min: samples " + ($f -join ', ') + " | mean " + [math]::Round(($f | Measure-Object -Average).Average, 1) + " | thermal after " + (Get-Thermal))
& $adb shell am force-stop $BcPackage
Get-Content $log
