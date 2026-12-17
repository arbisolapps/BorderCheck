param([string[]]$Commands, [string[]]$Done, [int]$Timeout = 900)
# Sends BorderCheck menu commands to the open Unity editor (Edit Mode) one at a time through
# Temp/BorderCheckCommand.txt and prints the [BorderCheck] log lines each one produced.
# Example:
#   .\editor_cmd.ps1 -Commands "BorderCheck/Build Driver Roster","BorderCheck/Capture Close-up Shots" `
#                    -Done "Driver roster|No driver models","Close-up shots written"
# Note: a menu command runs whatever code Unity has compiled. After editing scripts, send
# "BorderCheck/Build BorderPost Scene (Milestone 1)" first (it triggers the refresh), wait for
# Library/ScriptAssemblies/Assembly-CSharp-Editor.dll to change, then send the commands again.
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$cmd = "$root\Temp\BorderCheckCommand.txt"; $log = "$root\Logs\Editor.log"
for ($k = 0; $k -lt $Commands.Count; $k++) {
    $c = $Commands[$k]; $d = if ($k -lt $Done.Count) { $Done[$k] } else { "\[BorderCheck\]" }
    $start = (Get-Item $log).Length
    [IO.File]::WriteAllText($cmd, "$c`n")
    $t = ""
    for ($i = 0; $i -lt $Timeout / 3; $i++) {
        Start-Sleep 3
        $fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite'); $fs.Seek($start, 0) | Out-Null
        $t = (New-Object IO.StreamReader($fs)).ReadToEnd(); $fs.Close()
        if ((-not (Test-Path $cmd)) -and ($t -match "$d|Exception|error CS")) { Start-Sleep 4; break }
    }
    $fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite'); $fs.Seek($start, 0) | Out-Null
    $t = (New-Object IO.StreamReader($fs)).ReadToEnd(); $fs.Close()
    "=== $c  (command file still pending: $(Test-Path $cmd))"
    ($t -split "`n" | Select-String "\[BorderCheck\]|Exception|error CS|Error" | Select-Object -First 15 | ForEach-Object { $_.Line.Substring(0, [Math]::Min(300, $_.Line.Length)) }) -join "`n"
}
