param([string]$Serial = $env:BC_SERIAL, [string[]]$Views, [string]$Mood = "goldenhour", [int]$Seconds = 45,
      [string]$Extra = "")
# Ambient occlusion cost on the fixed views (visual pass D6): each view launched twice, uncapped and dry, once with AO
# and once with -noao, in the same sitting. Reads the FpsOverlay lines ("[BorderCheck] FPS avg N over 5s"), drops the
# first (loading), and prints the median per view and run. Appends to Builds/Device/ao_fps.txt.
# Start on a cool phone (thermal status 0); the script prints the status before each launch. -uncapped keeps the
# thermal governor at level 0, which is also what keeps AO on.
#   .\ao_fps.ps1 -Serial 29211FDH200FT8
#   .\ao_fps.ps1 -Serial 29211FDH200FT8 -Views stop,yard -Mood morning
. "$PSScriptRoot\common.ps1"
if (-not $Serial) { Write-Error "Pass -Serial: several phones may be attached."; exit 1 }
$allViews = [ordered]@{
    farroad = "0,1.7,-4,0,1.2,-60"
    stop    = "4.5,1.7,5,1.5,0,-1"
    desk    = "-3.55,1.65,-0.15,2.3,1.2,1.4"
    yard    = "12,1.7,6,20,0.8,-8"
    pit     = "10.6,1.7,11.8,6.8,0.4,6.5"
}
if (-not $Views) { $Views = $allViews.Keys }
$log = Join-Path $BcDeviceOut "ao_fps.txt"
"--- $(Get-Date -Format s) mood $Mood, $Seconds s per run $Extra" | Add-Content $log
function Get-Thermal { (& $adb -s $Serial shell dumpsys thermalservice | Select-String "Thermal Status: (\d)").Matches[0].Groups[1].Value }
function Get-Median($xs) { $s = @($xs | Sort-Object); if ($s.Count -eq 0) { return "n/a" }; $s[[int][math]::Floor(($s.Count - 1) / 2)] }
foreach ($v in $Views) {
    foreach ($run in "ao", "noao") {
        $flags = "-mood $Mood -weather dry -view $($allViews[$v]) -uncapped $Extra" + $(if ($run -eq "noao") { " -noao" } else { "" })
        $therm = Get-Thermal
        & $adb -s $Serial shell am force-stop $BcPackage
        & $adb -s $Serial logcat -c
        & $adb -s $Serial shell am start -S -n $BcActivity -e unity "'$flags'" | Out-Null
        Start-Sleep $Seconds
        $lines = & $adb -s $Serial logcat -d -s Unity
        $fps = $lines | Select-String "FPS avg ([\d.]+)" | ForEach-Object { [double]$_.Matches[0].Groups[1].Value } | Select-Object -Skip 1
        $aoLine = $lines | Select-String "Ambient occlusion (on|off)" | Select-Object -Last 1
        $ao = if ($aoLine) { $aoLine.Matches[0].Groups[1].Value } else { "none" }
        $line = "{0,-8} {1,-5} median {2,5}  samples {3}  (AO log: {4}; thermal before {5})" -f $v, $run, (Get-Median $fps), ($fps -join ", "), $ao, $therm
        $line; Add-Content $log $line
    }
}
& $adb -s $Serial shell am force-stop $BcPackage
"thermal after: $(Get-Thermal)"
