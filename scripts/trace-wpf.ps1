# Checks the frame count of Microsoft's WPF with WPF's own trace events (ETW provider Microsoft-Windows-WPF).
# WPF has no frame counter to read, so the benchmark counts one frame per change; this counts the frames it really presented
# in the measured time, and how long drawing and presenting took. A separate pass, because tracing costs time too.
# Usage: trace-wpf.ps1 -Results <folder> -Size <width>x<height>, as an administrator.
param([string]$Results = "results/etw", [string]$Size = "1280x800")
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$Results = (New-Item -ItemType Directory -Force $Results).FullName
$scenarios = -split "editor-type editor-caret editor-scroll form-hover grid-scroll shapes fullwindow effects"
$renderBegin, $renderEnd, $presentBegin, $presentEnd = 11032, 11033, 11034, 11035
$session = "bench-wpf"
$failed = 0

function Measure-Pairs($events, [int]$begin, [int]$end) {
  # The composition thread draws one frame at a time, so a begin belongs to the next end on the same thread.
  $open = @{}; $total = 0.0; $count = 0
  foreach ($event in $events) {
    if ($event.Id -eq $begin) { $open[$event.ThreadId] = $event.TimeCreated }
    elseif ($event.Id -eq $end -and $open.ContainsKey($event.ThreadId)) {
      $total += ($event.TimeCreated - $open[$event.ThreadId]).TotalMilliseconds; $count++
      $open.Remove($event.ThreadId)
    }
  }
  return @{ Count = $count; Ms = $total }
}

$rows = @("| Scenario | Changes | Drawing passes per change | Presents per change | Drawing ms per change | Presenting ms per change |", "|---|---:|---:|---:|---:|---:|")
foreach ($scenario in $scenarios) {
  $trace = "$Results/$scenario.etl"; $json = "$Results/$scenario.json"
  # Keyword 0x1000 is graphics, level 4 is information.
  logman create trace $session -p "{E13B77A8-14B6-11DE-8069-001B212B5009}" 0x1000 4 -o $trace -ets | Out-Null
  if ($LASTEXITCODE) { Write-Host "${scenario}: the trace did not start ($LASTEXITCODE)"; $failed = 1; continue }
  try {
    dotnet "$root/src/Wpf/bin/Release/net10.0-windows/Bench.Wpf.dll" --bench-scenario $scenario --bench-out $json --bench-limit 8 --bench-size $Size
    $code = $LASTEXITCODE
  } finally { logman stop $session -ets | Out-Null }
  if ($code -ne 0) { Write-Host "${scenario}: FAILED (exit $code)"; $failed = 1; continue }

  $run = Get-Content $json -Raw | ConvertFrom-Json
  $from = ([datetime]$run.measured_from).ToUniversalTime(); $to = ([datetime]$run.measured_to).ToUniversalTime()
  $filter = @{ Path = $trace; Id = $renderBegin, $renderEnd, $presentBegin, $presentEnd }
  $events = @(Get-WinEvent -FilterHashtable $filter -Oldest -ErrorAction SilentlyContinue |
    Where-Object { $time = $_.TimeCreated.ToUniversalTime(); $time -ge $from -and $time -le $to })
  $draw = Measure-Pairs $events $renderBegin $renderEnd
  $present = Measure-Pairs $events $presentBegin $presentEnd
  if ($present.Count -eq 0) { Write-Host "${scenario}: no present events"; $failed = 1 }
  $steps = [math]::Max(1, $run.steps)
  $rows += "| $scenario | $($run.steps) | {0:F2} | {1:F2} | {2:F2} | {3:F2} |" -f ($draw.Count / $steps), ($present.Count / $steps), ($draw.Ms / $steps), ($present.Ms / $steps)
  Remove-Item $trace
}
$rows | Set-Content "$Results/summary.md"
$rows | Write-Host
exit $failed
