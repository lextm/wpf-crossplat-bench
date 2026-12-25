# Runs every scenario on every stack in the current Windows session: OpenAvalon with its own renderer (ProGPU), WPF NT,
# Microsoft's WPF, and OpenAvalon as it is by default on Windows, where it draws with Microsoft's renderer (MIL).
# Usage: run-windows.ps1 -Rounds <n> -Results <folder> -Size <width>x<height>
# $env:SCENARIOS = "idle shapes" runs only these, $env:STACKS = "WpfNt Wpf" only those. Needs their Release builds and the .NET 10 desktop
# runtime. -FirstFrame is how many seconds a window may take to show its first frame.
param([int]$Rounds = 5, [string]$Results = "results", [string]$Size = "1280x800", [int]$FirstFrame = 30)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot
$Results = (New-Item -ItemType Directory -Force $Results).FullName
$scenarios = if ($env:SCENARIOS) { -split $env:SCENARIOS } else { -split "editor-type editor-caret editor-scroll form-hover grid-scroll shapes fullwindow effects idle" }
$stacks = @(
  @{ Name = "OpenAvalon"; Dll = "$root/src/OpenAvalon/bin/Release/net10.0/Bench.OpenAvalon.dll"; ProGpu = "1" },
  @{ Name = "WpfNt"; Dll = "$root/src/WpfNt/bin/Release/net10.0/Bench.WpfNt.dll" },
  @{ Name = "Wpf"; Dll = "$root/src/Wpf/bin/Release/net10.0-windows/Bench.Wpf.dll" },
  @{ Name = "OpenAvalonMil"; Dll = "$root/src/OpenAvalon/bin/Release/net10.0/Bench.OpenAvalon.dll"; ProGpu = "0" })
if ($env:STACKS) { $stacks = @($stacks | Where-Object { $_.Name -in (-split $env:STACKS) }) }
$width, $height = $Size.Split("x") | ForEach-Object { [int]$_ }

function Save-Screen([string]$file) {
  $bitmap = [System.Drawing.Bitmap]::new($width, $height)
  $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
  try {
    $graphics.CopyFromScreen(0, 0, 0, 0, $bitmap.Size)
    $bitmap.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
  } finally { $graphics.Dispose(); $bitmap.Dispose() }
}

$failed = 0
foreach ($round in 1..$Rounds) {
  foreach ($scenario in $scenarios) {
    foreach ($turn in 0..($stacks.Count - 1)) {
      # The stack that goes first changes every round.
      $stack = $stacks[($turn + $round - 1) % $stacks.Count]
      $name = "$scenario-$($stack.Name)-$round"
      $json = "$Results/$name.json"; $shot = "$Results/$scenario-$($stack.Name).png"
      $arguments = @("`"$($stack.Dll)`"", "--bench-scenario", $scenario, "--bench-out", "`"$json`"", "--bench-limit", "8", "--bench-size", $Size, "--bench-first-frame", $FirstFrame)
      if ($round -eq 1) { $arguments += @("--bench-shot", "`"$shot`"") }
      $env:OPENAVALON_WINDOWS_MANAGED_RENDERER = $stack.ProGpu
      $process = Start-Process dotnet $arguments -PassThru -NoNewWindow -RedirectStandardOutput "$Results/$name.log" -RedirectStandardError "$Results/$name.err.log"
      $null = $process.Handle # Without this the exit code is lost.
      $clock = [System.Diagnostics.Stopwatch]::StartNew()
      while (-not $process.WaitForExit(200)) {
        if ($clock.Elapsed.TotalSeconds -gt 120 + $FirstFrame) { $process.Kill($true); $process.WaitForExit(); break }
        if ((Test-Path "$shot.ready") -and (Get-Item "$shot.ready").Length -gt 0) {
          try { Save-Screen $shot } catch { Write-Host "${name}: no screenshot, $_" }
          Remove-Item "$shot.ready"
        }
      }
      if ($process.ExitCode -ne 0 -or -not (Test-Path $json)) {
        Write-Host "${name}: FAILED (exit $($process.ExitCode))"
        Get-Content "$Results/$name.log", "$Results/$name.err.log" -Tail 20
        $failed = 1
      } else { Write-Host "${name}: done in $([int]$clock.Elapsed.TotalSeconds) s" }
    }
  }
}
exit $failed
