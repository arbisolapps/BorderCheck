param([string]$Do)
# Drive a tap test on the phone. Steps separated by ';':
#   launch | tap x y | swipe x1 y1 x2 y2 | wait ms | shot name | log
# Screenshots go to Builds\Device\walk\<name>.png plus a 1200x540 <name>_s.jpg.
. "$PSScriptRoot\common.ps1"
$out = Join-Path $BcDeviceOut "walk"
New-Item -ItemType Directory -Force $out | Out-Null
foreach ($cmd in ($Do -split ';')) {
  $p = $cmd.Trim() -split '\s+'
  switch ($p[0]) {
    'launch' { Start-BcApp "-weather dry"; Start-Sleep 14 }
    'tap'    { & $adb shell input tap $p[1] $p[2] }
    'swipe'  { & $adb shell input swipe $p[1] $p[2] $p[3] $p[4] 500 }
    'wait'   { Start-Sleep -Milliseconds ([int]$p[1]) }
    'shot'   { & $adb shell screencap -p /sdcard/w.png; & $adb pull /sdcard/w.png "$out\$($p[1]).png" | Out-Null
               python -I -X utf8 -c "from PIL import Image; Image.open(r'$out\$($p[1]).png').convert('RGB').resize((1200,540)).save(r'$out\$($p[1])_s.jpg', quality=85)" }
    'log'    { & $adb logcat -d -s Unity | Select-String "\[BorderCheck\] (Walk|Arriv|Entry|Let|Waved|Turned|Depart)|Exception" | ForEach-Object { $_.Line -replace '^.*Unity\s+:\s*','' } | Select-Object -Last 12 }
  }
}
