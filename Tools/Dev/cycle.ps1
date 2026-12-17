param([switch]$NoShots, [switch]$ShotsOnly, [string]$Extra = "", [string]$ExtraDone = "\[BorderCheck\] (.*written|.*complete|.*finished)")
# Focus Unity, wait for script compile, rebuild the scene, capture review shots, print brightness.
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$cmd = "$root\Temp\BorderCheckCommand.txt"; $log = "$root\Logs\Editor.log"
if (-not ("WCycle" -as [type])) {
Add-Type @"
using System; using System.Runtime.InteropServices;
public class WCycle { [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern void keybd_event(byte k,byte s,uint f,UIntPtr e); }
"@ }
function Wait-For($pat, $sec, $start) {
    for ($i = 0; $i -lt $sec / 3; $i++) {
        Start-Sleep 3
        $fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite'); $fs.Seek($start, 0) | Out-Null
        $t = (New-Object IO.StreamReader($fs)).ReadToEnd(); $fs.Close()
        if ($t -match $pat) { return $t }
    }
    return "TIMEOUT`n$t"
}
function Send($line, $pat, $sec) {
    $start = (Get-Item $log).Length
    [IO.File]::WriteAllText($cmd, "$line`n")
    $t = Wait-For $pat $sec $start
    ($t -split "`n" | Select-String "error CS|Exception|TIMEOUT|$pat" | Select-Object -First 6 | ForEach-Object Line) -join "`n"
}
# Unity refreshes assets only when it gains focus, so bounce focus to Explorer and back.
$p = Get-Process Unity | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1
$o = Get-Process explorer | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1
foreach ($h in @($o.MainWindowHandle, $p.MainWindowHandle)) {
    if (-not $h) { continue }
    [WCycle]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [WCycle]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    [WCycle]::SetForegroundWindow($h) | Out-Null
    Start-Sleep 2
}
# Wait until the editor assembly is newer than every script, so the build never runs stale code.
$dlls = @("$root\Library\ScriptAssemblies\Assembly-CSharp.dll", "$root\Library\ScriptAssemblies\Assembly-CSharp-Editor.dll")
$newest = (Get-ChildItem "$root\Assets" -Recurse -Filter *.cs | Sort-Object LastWriteTime -Descending | Select-Object -First 1).LastWriteTime
$ok = $false
for ($i = 0; $i -lt 60; $i++) { if ((($dlls | ForEach-Object { (Get-Item $_).LastWriteTime }) | Measure-Object -Maximum).Maximum -gt $newest) { $ok = $true; break }; Start-Sleep 3 }
$fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite'); $fs.Seek([Math]::Max(0, $fs.Length - 60000), 0) | Out-Null
$t = (New-Object IO.StreamReader($fs)).ReadToEnd(); $fs.Close()
$errs = ($t -split "`n" | Select-String "error CS" | Select-Object -Last 5 | ForEach-Object Line) -join "`n"
"compile: " + $(if ($ok) { "up to date" } else { "NOT COMPILED" }) + " $errs"
if (-not $ok) { return }
Start-Sleep 8
# -ShotsOnly re-captures the review shots on the scene as it is (after an edit to runtime or shot code only).
if (-not $ShotsOnly) { Send "BorderCheck/Build BorderPost Scene (Milestone 1)" "BorderPost scene built" 400 }
if ($Extra) { Start-Sleep 3; Send $Extra $ExtraDone 900 }
if (-not $NoShots) {
    Start-Sleep 3
    Send "BorderCheck/Capture Review Shots" "Review shots written" 300
    & python -I -X utf8 -c "
from PIL import Image, ImageStat; import glob,os
os.chdir(r'$root\Builds\Shots')
print(' '.join(f'{os.path.basename(f)[:2]}={ImageStat.Stat(Image.open(f).convert(chr(76))).mean[0]:.0f}' for f in sorted(glob.glob('*.png'))))
ims=[Image.open(f).convert('RGB') for f in ['01_approach.png','02_establishing.png','04_inbound_lane.png','08_concept_angle.png']]
w,h=ims[0].size; s=Image.new('RGB',(w,h))
for i,im in enumerate(ims): s.paste(im.resize((w//2,h//2)),((i%2)*w//2,(i//2)*h//2))
s.save(r'$root\Builds\review_grid.png')"
}
