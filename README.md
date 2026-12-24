# wpf-crossplat-bench

The same WPF code on two cross-platform WPF stacks, measured side by side on Linux Wayland in GitHub Actions, and by
hand on a Mac with a real GPU:

- [OpenAvalon](https://github.com/lextudio/openavalon) (LibreWPF on ProGPU, a WebGPU renderer)
- [WPF NT](https://github.com/iceteagroup/WPF-NT) (a managed CPU renderer)

The author of this repository also maintains OpenAvalon. The scenarios, and the raw results and
screenshots of every run in GitHub Actions, are public so that anyone can check or repeat them.

## Results

Measured on 2026-12-23 with OpenAvalon 12.0.0-preview.213 and WPF NT 1.0.0-preview.13. OpenAvalon 12.0.0-preview.208 is
the version before its work on idle windows. All numbers are medians over five processes, per change of the view; the
Mac's idle window has three processes, measured on 2026-12-24.
`python3 data/tables.py` prints these tables from the raw results in [`data`](data).

> **Correction, 2026-12-24.** The idle CPU times published here first were wrong, most of all OpenAvalon's on Linux
> (20 to 25 ms per second). The benchmark let the window rest for only five seconds, and .NET's JIT compiler was still
> working on code from the start and from the measurement itself. It now warms up the measurement and rests for 30 seconds.
> The Mac was measured again and its numbers replaced. The Linux runners were not, so their idle CPU times are withdrawn.
> See "The idle window, before and after the correction". The cost of a change is not affected.

In short:

- **With a GPU, OpenAvalon needs much less CPU per change:** a quarter to a fifth of WPF NT's for small changes of a code
  view or a form and for a scrolling grid, a tenth for shapes, and far less still when the whole window or effects are drawn.
- **Without a GPU, WPF NT is far ahead** in everything but effects on x64, because OpenAvalon's GPU work then runs on the CPU.
- **At rest, preview.213 closes most of the gap on the Mac:** about a third of preview.208's CPU time and 151 instead of
  244 MB, about as much as WPF NT's 159 MB. It still uses 1.7 times WPF NT's CPU time. The cost of a change has not moved
  between the two previews.
- **WPF NT uses less memory while it works** (all scenarios on the Mac but `editor-scroll`, and all on Linux) **and starts faster.**

### Mac with a GPU

Apple M1 Pro, macOS 27.3, window of 1280x800 points at scale 2. The three builds took turns. Other programs were running
(load 4 to 38 on 10 cores), so differences of some tenths of a millisecond mean nothing, and startup is only a rough number.

| Scenario | CPU ms: preview.208 | preview.213 (GPU ms) | WPF NT | Whole cycle ms: preview.213 | WPF NT | MB: preview.208 | preview.213 | WPF NT |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `editor-type` | 2.9 | 2.4 (+0.9) | 11.8 | 9.5 | 11.4 | 268 | 240 | 197 |
| `editor-caret` | 3.2 | 2.2 (+0.8) | 11.1 | 9.3 | 10.8 | 269 | 237 | 194 |
| `editor-scroll` | 3.8 | 3.7 (+0.8) | 14.8 | 9.3 | 13.8 | 270 | 241 | 251 |
| `form-hover` | 3.6 | 3.4 (+0.8) | 13.6 | 9.7 | 13.2 | 294 | 262 | 208 |
| `grid-scroll` | 25.7 | 26.0 (+2.1) | 101 | 25.7 | 33.5 | 388 | 338 | 289 |
| `shapes` | 5.2 | 4.7 (+3.8) | 47.9 | 9.1 | 17.1 | 251 | 253 | 196 |
| `fullwindow` | 1.9 | 1.7 (+4.4) | 139 | 12.1 | 34.1 | 218 | 218 | 172 |
| `effects` | 9.5 | 9.3 (+6.7) | 3964 | 12.7 | 486 | 383 | 351 | 226 |

| | preview.208 | preview.213 | WPF NT |
|---|---:|---:|---:|
| CPU ms per second, idle | 29.8 | 10.7 | 6.1 |
| M instructions per second, idle | 86.2 | 23.3 | 29.2 |
| Memory MB, idle | 244 | 151 | 159 |
| Startup ms, 45 runs | 3302 | 2274 | 1424 |

The frame rate of the display limits the whole cycle: about 8.3 ms is the shortest possible. The idle rows come from three
rounds of their own (load 9 to 41), with the corrected method. Five were planned; the fourth was stopped before it had
a result.

### Linux without a GPU

GitHub's hosted runners, sway on Wayland, Mesa's llvmpipe as the "GPU"
([run of preview.213](https://github.com/lextm/wpf-crossplat-bench/actions/runs/51482578984),
[run of preview.208](https://github.com/lextm/wpf-crossplat-bench/actions/runs/51393558872)). OpenAvalon's numbers contain
the work a GPU would do; see "Reading the results of GitHub Actions" below.

| CPU ms: OpenAvalon preview.213 / WPF NT | x64, 1280x800 | Arm, 1280x800 | x64, 2560x1440 | Arm, 2560x1440 |
|---|---:|---:|---:|---:|
| `editor-type` | 98.7 / 1.0 | 193 / 1.8 | 333 / 1.7 | 552 / 1.8 |
| `editor-caret` | 99.1 / 0.5 | 192 / 0.6 | 330 / 1.0 | 551 / 1.4 |
| `editor-scroll` | 103 / 4.6 | 197 / 3.8 | 339 / 9.6 | 558 / 6.6 |
| `form-hover` | 104 / 2.4 | 195 / 0.8 | 284 / 1.4 | 455 / 0.8 |
| `grid-scroll` | 245 / 97.3 | 492 / 77.0 | 761 / 203 | 1293 / 135 |
| `shapes` | 129 / 36.3 | 229 / 27.0 | 219 / 40.4 | 338 / 25.7 |
| `fullwindow` | 472 / 87.9 | 936 / 52.9 | 1646 / 282 | 3331 / 163 |
| `effects` | 233 / 540 | 415 / 276 | 444 / 615 | 718 / 276 |

| Idle and startup: preview.208 / preview.213 / WPF NT | x64, 1280x800 | Arm, 1280x800 | x64, 2560x1440 | Arm, 2560x1440 |
|---|---:|---:|---:|---:|
| Memory MB, idle | 259 / 243 / 112 | 264 / 249 / 116 | 330 / 264 / 144 | 335 / 270 / 148 |
| Startup, times WPF NT's in the same job | 2.1 / 2.1 / 1 | 2.0 / 2.0 / 1 | 2.4 / 2.4 / 1 | 2.4 / 2.5 / 1 |

- There is no idle CPU time for these runners: the old numbers are withdrawn, and the corrected method has not run there yet.
  The memory still comes from the old method. In the container below, the method made little difference to it.
- The x64 runners at 2560x1440 had different processors in the two runs, so compare the previews there only through WPF NT.

### The idle window, before and after the correction

A Linux container (Arm, 4 cores, llvmpipe, 1280x800) on the same Mac, three processes each, taking turns. It shows what the
method did to the numbers. It does not replace the withdrawn ones, because the machine is a different one, and
preview.208 was not measured.

| CPU ms per second (JIT) | OpenAvalon preview.213 | WPF NT |
|---|---:|---:|
| Rested for 5 s, as before | 52.30 (50.08) | 2.64 (2.62) |
| Warmed up, rested for 30 s | 2.20 (0.33) | 0.01 (0.00) |

## What is measured

`src/Shared` holds the scenarios. They use only WPF's public API; the two stacks differ only in `Probe.cs`, which reads
how many frames the window has presented. A run is one process and one scenario: it changes the view, waits for the next
presented frame, and repeats. The two stacks alternate on the same machine, and who goes first changes every round.

| Scenario | The change |
|---|---|
| `editor-type` | One line of a code view is drawn again |
| `editor-caret` | A caret appears or disappears |
| `editor-scroll` | A code view scrolls by one line |
| `form-hover` | One of 120 controls changes its background |
| `grid-scroll` | A virtualized DataGrid scrolls by one row |
| `shapes` | 48 gradient shapes rotate |
| `fullwindow` | Eight translucent gradients over the whole window change |
| `effects` | 12 drop shadows and 4 blurs move |
| `idle` | Nothing, for five seconds, after the window has rested for 30 |

## Reading the results of GitHub Actions

- **The runners have no GPU.** OpenAvalon's WebGPU renderer then runs on llvmpipe, Mesa's software Vulkan driver, which
  does the GPU's work on the CPU. Two columns bound what is left on the CPU of a machine with a GPU:
  - "CPU without both" leaves out llvmpipe's worker threads and the JIT. It is too high, because Mesa also draws on the
    thread that submits (vertices, set-up).
  - "Change + scene" is the median time of the change itself plus ProGPU's own timers for compiling the scene and filling
    its buffers. It is too low, because encoding, the real driver, layout and data binding after the change are not in it.
    `effects` is the exception: its offscreen passes may be submitted, and so drawn by Mesa, while the scene is compiled.
- **CPU time per change** is the main number. Latency also contains the compositor's 240 Hz frame callbacks and the
  polling, which sleeps 0.2 ms at a time. In the first run (commit `b428654`) the polling thread did not sleep but kept
  one core busy. Its own CPU time was never counted, but the latencies of that run are too high wherever a stack needed
  that core.
- WPF NT counts a frame when it is rendered, OpenAvalon when it is presented.
- Hosted runners differ from run to run. Compare the two stacks within one job, not numbers of different jobs.

## Running it

OpenAvalon is pinned to its newest preview, which is on GitHub Packages before it is on nuget.org. GitHub asks for a token
even for public packages, so set one that may read packages. With the GitHub CLI:

```sh
gh auth refresh --scopes read:packages
export NuGetPackageSourceCredentials_lextudio="Username=token;Password=$(gh auth token)"
```

Then, on Linux:

```sh
dotnet build src/OpenAvalon -c Release
dotnet build src/WpfNt -c Release
./scripts/run-wayland.sh 1280x800 5 results
python3 scripts/summarize.py results
```

## On a Mac

`run-macos.sh` runs the same scenarios in AppKit windows on the machine's own GPU. GitHub's macOS runners are not used.

```sh
./scripts/run-macos.sh 5 results/mac
python3 scripts/summarize-macos.py results/mac
```

- CPU time and instructions come from the kernel's counters. Instructions depend much less than time on other programs
  and on whether a thread runs on a fast or a slow core. The thread that waits for frames is left out of both.
- "GPU ms" is what the graphics driver accounts to the process. It does not contain the window server's work.
- "Whole cycle" is the time from one change to the next. Use it instead of "Frame counted after": WPF NT counts a frame
  when it is rendered, and on macOS most of its time for a small change comes after that, when Core Animation converts
  the colors of the window's bitmap on the main thread.
- The font is Arial instead of DejaVu Sans.
- Screenshots need an unlocked screen and the permission to record it. Without them only the pictures are missing.
