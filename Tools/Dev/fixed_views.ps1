param([Parameter(Mandatory)][string]$Out, [string]$Serial = $env:BC_SERIAL, [string[]]$Views, [string[]]$Sets,
      [string]$Extra = "", [int]$Settle = 22, [switch]$Force)
# Captures the visual pass's fixed-view set on the phone (docs/PLAN_VISUAL_PASS.md section 5): each view under each
# mood and weather, one cold launch per picture, saved as Builds/Device/<Out>/<view>_<mood>_<weather>.png.
# Pictures already in the folder are kept unless -Force. -Views / -Sets pick a subset, e.g.
#   .\fixed_views.ps1 -Out visual_after_batch1 -Serial 29211FDH200FT8 -Views farroad,stop -Sets goldenhour_rain
# -Extra adds launch switches (e.g. "-qualityTier low"). Always pass -Serial when more than one phone is attached.
. "$PSScriptRoot\common.ps1"
if (-not $Serial) { Write-Error "Pass -Serial: several phones may be attached."; exit 1 }
$allViews = [ordered]@{
    farroad = "0,1.7,-4,0,1.2,-60"            # down the inbound road from the entry barrier
    stop    = "4.5,1.7,5,1.5,0,-1"            # the lane: officer's side of a car at the inspection stop
    desk    = "-3.85,1.45,0.3,-2.65,1.15,0.3" # the booth desk view (PostOverview anchor; batch 5 moved it, was -3.55,1.65,-0.15 to 2.3,1.2,1.4)
    yard    = "12,1.7,6,20,0.8,-8"            # the east yard toward the search hangar and impound
    pit     = "10.6,1.7,11.8,6.8,0.4,6.5"     # beside the pit bay: cones, sign, pit
}
$allSets = "morning_dry", "morning_rain", "goldenhour_dry", "goldenhour_rain", "dusk_dry", "dusk_drizzle", "nightstorm_dry", "nightstorm_rain"
if (-not $Views) { $Views = $allViews.Keys }
if (-not $Sets) { $Sets = $allSets }
$dir = Join-Path $BcDeviceOut $Out
New-Item -ItemType Directory -Force $dir | Out-Null
& $adb -s $Serial shell input keyevent KEYCODE_WAKEUP
$stay = (& $adb -s $Serial shell settings get global stay_on_while_plugged_in).Trim()
& $adb -s $Serial shell svc power stayon usb
foreach ($set in $Sets) {
    $mood, $weather = $set -split "_"
    foreach ($v in $Views) {
        $file = Join-Path $dir "${v}_$set.png"
        if ((Test-Path $file) -and -not $Force) { "keep  ${v}_$set"; continue }
        & $adb -s $Serial shell am force-stop $BcPackage
        & $adb -s $Serial logcat -c
        & $adb -s $Serial shell am start -S -n $BcActivity -e unity "'-mood $mood -weather $weather -view $($allViews[$v]) $Extra'" | Out-Null
        Start-Sleep $Settle
        & $adb -s $Serial shell screencap -p /sdcard/bc_view.png
        & $adb -s $Serial pull /sdcard/bc_view.png $file | Out-Null
        $warn = & $adb -s $Serial logcat -d -s Unity | Select-String "Exception|Thermal level [1-9]" | Select-Object -First 1
        "shot  ${v}_$set" + $(if ($warn) { "   !! $($warn.Line -replace '^.*?Unity\s+:\s', '')" })
    }
}
& $adb -s $Serial shell am force-stop $BcPackage
& $adb -s $Serial shell settings put global stay_on_while_plugged_in $stay
"thermal: " + ((& $adb -s $Serial shell dumpsys thermalservice | Select-String "Thermal Status" | Select-Object -First 1).Line)
