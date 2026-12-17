param([string]$Name, [string]$View, [string]$Tier = "high", [string]$Weather = "")
# Cold-launch on the phone with the camera pinned to -view px,py,pz,tx,ty,tz and pull a screenshot
# to Builds\Device\view_<Name>.png.
. "$PSScriptRoot\common.ps1"
$unityArgs = "-qualityTier $Tier -view $View"
if ($Weather) { $unityArgs += " -weather $Weather" }
Start-BcApp $unityArgs
Start-Sleep 13
& $adb shell screencap -p /sdcard/bc_view.png
& $adb pull /sdcard/bc_view.png "$BcDeviceOut\view_$Name.png" | Out-Null
(& $adb logcat -d -s Unity | Select-String "Fixed review view|Weather:" | ForEach-Object Line) -join "`n"
