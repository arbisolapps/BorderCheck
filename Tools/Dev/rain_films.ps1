param([Parameter(Mandatory)][string]$Out, [string]$Serial = $env:BC_SERIAL, [int]$Settle = 14, [int]$Seconds = 12,
      [switch]$NoFilms, [switch]$NoFps, [int]$FpsSeconds = 50)
# Rain-quality evidence for the visual pass, batch 4 (docs/PLAN_VISUAL_PASS.md, D14):
#  - films: a 12 s screen recording of the farroad and stop views in GoldenHour rain and NightStorm rain,
#    saved as Builds/Device/<Out>/<view>_<mood>_rain.mp4, plus a still of each at the start of the film;
#  - frame rate: NightStorm rain on the stop view, uncapped (normal tier) and Low tier, FPS samples summarised as
#    median and 10th percentile, with total memory at the end, written to Builds/Device/<Out>/fps.txt.
# Run it before and after a change in the same sitting, with the phone cool for the frame-rate part.
. "$PSScriptRoot\common.ps1"
if (-not $Serial) { Write-Error "Pass -Serial: several phones may be attached."; exit 1 }
$views = [ordered]@{ farroad = "0,1.7,-4,0,1.2,-60"; stop = "4.5,1.7,5,1.5,0,-1" }
$dir = Join-Path $BcDeviceOut $Out
New-Item -ItemType Directory -Force $dir | Out-Null
& $adb -s $Serial shell input keyevent KEYCODE_WAKEUP
Start-Sleep 1
# A locked phone records its lock screen, not the game: stop instead of filming it.
if ((& $adb -s $Serial shell dumpsys window | Out-String) -match "mDreamingLockscreen=true|mShowingLockscreen=true|isKeyguardShowing=true") {
    Write-Error "The phone is locked: unlock it (and keep it awake) before filming."; exit 1
}
$stay = (& $adb -s $Serial shell settings get global stay_on_while_plugged_in).Trim()
& $adb -s $Serial shell svc power stayon usb

function Start-View([string]$unityArgs) {
    & $adb -s $Serial shell am force-stop $BcPackage
    & $adb -s $Serial logcat -c
    & $adb -s $Serial shell am start -S -n $BcActivity -e unity "'$unityArgs'" | Out-Null
}

if (-not $NoFilms) {
    foreach ($mood in "goldenhour", "nightstorm") {
        foreach ($v in $views.Keys) {
            $name = "${v}_${mood}_rain"
            Start-View "-mood $mood -weather rain -view $($views[$v])"
            Start-Sleep $Settle
            & $adb -s $Serial shell screencap -p /sdcard/bc_view.png
            & $adb -s $Serial shell screenrecord --time-limit $Seconds --bit-rate 12000000 /sdcard/bc_film.mp4
            & $adb -s $Serial pull /sdcard/bc_view.png (Join-Path $dir "$name.png") | Out-Null
            & $adb -s $Serial pull /sdcard/bc_film.mp4 (Join-Path $dir "$name.mp4") | Out-Null
            $warn = & $adb -s $Serial logcat -d -s Unity | Select-String "Exception" | Select-Object -First 1
            "film  $name" + $(if ($warn) { "   !! $($warn.Line -replace '^.*?Unity\s+:\s', '')" })
        }
    }
}

function Measure-Run([string]$label, [string]$extra) {
    Start-View "-mood nightstorm -weather rain -fps -view $($views['stop']) $extra"
    Start-Sleep $FpsSeconds
    $log = & $adb -s $Serial logcat -d -s Unity
    $mem = (& $adb -s $Serial shell "dumpsys meminfo $BcPackage" | Select-String "TOTAL PSS:\s+(\d+)").Matches
    $fps = $log | Select-String "FPS avg ([\d.]+)" | ForEach-Object { [double]$_.Matches[0].Groups[1].Value } | Select-Object -Skip 2
    $sorted = @($fps | Sort-Object)
    $median = if ($sorted.Count) { $sorted[[int][math]::Floor($sorted.Count / 2)] } else { "n/a" }
    $p10 = if ($sorted.Count) { $sorted[[int][math]::Floor($sorted.Count * 0.1)] } else { "n/a" }
    $thermal = ($log | Select-String "Thermal level [1-9]" | Select-Object -First 1)
    $exc = ($log | Select-String "Exception" | Select-Object -First 1)
    "$label : median $median, p10 $p10, samples $($sorted.Count), PSS $(if ($mem) { [int]($mem[0].Groups[1].Value) / 1024 } else { 'n/a' }) MB" +
        $(if ($thermal) { ", THERMAL" }) + $(if ($exc) { ", EXCEPTION: $($exc.Line -replace '^.*?Unity\s+:\s', '')" })
}

if (-not $NoFps) {
    $lines = @(
        "thermal before: " + ((& $adb -s $Serial shell dumpsys thermalservice | Select-String "Thermal Status" | Select-Object -First 1).Line),
        (Measure-Run "normal uncapped" "-uncapped"),
        (Measure-Run "low tier" "-qualityTier low")
    )
    $lines | Set-Content (Join-Path $dir "fps.txt")
    $lines
}
& $adb -s $Serial shell am force-stop $BcPackage
& $adb -s $Serial shell settings put global stay_on_while_plugged_in $stay
