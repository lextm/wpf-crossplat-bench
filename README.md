# wpf-crossplat-bench

The same WPF code on two cross-platform WPF stacks, measured side by side on Linux Wayland and Windows in GitHub Actions,
and by hand on a Mac with a real GPU:

- [OpenAvalon](https://github.com/lextudio/openavalon) (LibreWPF on ProGPU, a WebGPU renderer)
- [WPF NT](https://github.com/iceteagroup/WPF-NT) (a managed CPU renderer)

On Windows, Microsoft's own WPF is measured with them.

The author of this repository also maintains OpenAvalon. The scenarios, and the raw results and
screenshots of every run in GitHub Actions, are public so that anyone can check or repeat them.

## Results

Measured on 2026-12-24, and on Windows on 2026-12-25, with OpenAvalon 12.0.0-preview.217 and WPF NT 1.0.0-preview.13.
OpenAvalon 12.0.0-preview.220, published later on 2026-12-25, has not been measured.
All numbers are medians over five processes, per change of the view. `python3 data/tables.py` prints these tables from the
raw results in [`data`](data), which also has the older previews.

In short:

- **With a GPU, OpenAvalon needs much less CPU per change:** a third to a fifth of WPF NT's for small changes of a code
  view or a form and for a scrolling grid, an eighth for shapes, and far less still when the whole window or effects are drawn.
- **Without a GPU, WPF NT is far ahead** of ProGPU in everything but effects on x64 Linux. OpenAvalon draws the whole window again, with
  fourfold multisampling, for every change, and a software driver then does that on the CPU. So even a blinking caret costs
  75 to 561 ms, against 0.3 to 1.7 ms.
- **On Windows OpenAvalon costs about what Microsoft's WPF does, because it draws with Microsoft's renderer there** unless
  it is told to use ProGPU. WPF NT and Microsoft's WPF each win some scenarios. All of this is without a GPU.
- **At rest, preview.217 uses very little CPU:** on the Mac 2.1 ms per second, less than WPF NT's 5.5 at the median, and
  below 1 ms on Linux, where WPF NT uses almost none. ProGPU on Windows is the exception, with 10.8 ms.
- **Between preview.213 and preview.217 only the window at rest got cheaper.** On the Arm runners, which had the same
  processor both times, the cost of every change is within 3%.
- **WPF NT uses less memory while it works** (all scenarios on the Mac but `editor-scroll`, and all on Linux) **and starts
  about twice as fast.** At rest the two are level on the Mac; on Linux WPF NT needs a half to three fifths.

> **Correction, 2026-12-24.** The idle CPU times published here first, for preview.208 and preview.213, were wrong, most of
> all OpenAvalon's on Linux (20 to 25 ms per second for preview.213). The benchmark let the window rest for only five
> seconds, and .NET's JIT compiler was still working on code from the start and from the measurement itself. It now warms
> up the measurement and rests for 30 seconds. In a Linux container the old method gave 52 ms per second for preview.213
> and the new one 2.2. All idle CPU times below come from the new method. The cost of a change was not affected.

### Mac with a GPU

Apple M1 Pro, macOS 27.3, window of 1280x800 points at scale 2. The two builds took turns. Other programs were running
(load 7 to 44 on 10 cores), so differences of about a millisecond mean nothing, and startup is only a rough number.

| Scenario | CPU ms: OpenAvalon (GPU ms) | WPF NT | Whole cycle ms: OpenAvalon | WPF NT | MB: OpenAvalon | WPF NT |
|---|---:|---:|---:|---:|---:|---:|
| `editor-type` | 3.0 (+1.0) | 11.7 | 9.9 | 11.2 | 243 | 198 |
| `editor-caret` | 2.3 (+0.8) | 11.6 | 10.9 | 11.3 | 236 | 195 |
| `editor-scroll` | 4.1 (+1.0) | 13.6 | 9.6 | 12.6 | 243 | 252 |
| `form-hover` | 4.2 (+1.0) | 12.0 | 11.9 | 11.5 | 261 | 209 |
| `grid-scroll` | 27.5 (+3.2) | 98.9 | 26.9 | 33.9 | 349 | 288 |
| `shapes` | 5.8 (+4.0) | 48.7 | 9.0 | 18.0 | 248 | 196 |
| `fullwindow` | 1.8 (+4.0) | 139 | 15.1 | 41.4 | 217 | 172 |
| `effects` | 12.1 (+7.9) | 4233 | 15.3 | 515 | 347 | 227 |

The frame rate of the display limits the whole cycle: about 8.3 ms is the shortest possible.

| | preview.208 | preview.213 | preview.217 | WPF NT |
|---|---:|---:|---:|---:|
| CPU ms per second, idle | 29.8 | 10.7 | 2.1 | 5.5 |
| M instructions per second, idle | 86.2 | 23.3 | 10.0 | 23.7 |
| Memory MB, idle | 244 | 151 | 149 | 146 |
| Startup, times WPF NT's in the same session | 2.3 | 1.6 | 1.9 | 1 |

The columns of preview.208 and preview.213 come from earlier sessions: the idle rows from three processes each on the
same day, the startup from the day before. In that idle session WPF NT used 6.1 ms per second. Its five runs of this session
range from 1.5 to 7.0, those of preview.217 from 2.0 to 3.3.

### Linux without a GPU

GitHub's hosted runners, sway on Wayland, Mesa's llvmpipe as the "GPU"
([run of preview.217](https://github.com/lextm/wpf-crossplat-bench/actions/runs/51671005805)). OpenAvalon's numbers contain
the work a GPU would do; see "Reading the results of GitHub Actions" below.

| CPU ms: OpenAvalon / WPF NT | x64, 1280x800 | Arm, 1280x800 | x64, 2560x1440 | Arm, 2560x1440 |
|---|---:|---:|---:|---:|
| `editor-type` | 77.0 / 0.8 | 193 / 1.7 | 351 / 3.3 | 562 / 2.0 |
| `editor-caret` | 74.6 / 0.3 | 192 / 0.7 | 350 / 1.7 | 561 / 1.5 |
| `editor-scroll` | 83.5 / 4.4 | 197 / 3.7 | 356 / 10.0 | 569 / 6.7 |
| `form-hover` | 77.1 / 1.8 | 196 / 0.8 | 327 / 2.0 | 464 / 0.9 |
| `grid-scroll` | 191 / 74.9 | 486 / 77.3 | 858 / 207 | 1314 / 142 |
| `shapes` | 107 / 28.1 | 230 / 27.1 | 264 / 42.5 | 346 / 26.2 |
| `fullwindow` | 350 / 58.1 | 926 / 53.0 | 3257 / 352 | 3347 / 164 |
| `effects` | 180 / 358 | 416 / 277 | 502 / 649 | 731 / 280 |

| Idle and startup | x64, 1280x800 | Arm, 1280x800 | x64, 2560x1440 | Arm, 2560x1440 |
|---|---:|---:|---:|---:|
| CPU ms per second, idle: OpenAvalon / WPF NT | 0.69 / 0.01 | 0.68 / 0.01 | 0.52 / 0.01 | 0.56 / 0.01 |
| Memory MB, idle: OpenAvalon / WPF NT | 249 / 121 | 303 / 168 | 261 / 143 | 317 / 193 |
| Startup, times WPF NT's in the same job: preview.213 / preview.217 | 2.1 / 2.1 | 2.0 / 2.0 | 2.4 / 2.5 | 2.5 / 2.4 |

The x64 runners had other processors than in the
[run of preview.213](https://github.com/lextm/wpf-crossplat-bench/actions/runs/51482578984), so compare the previews there
only through WPF NT.

### Windows without a GPU

One of GitHub's hosted `windows-2025` runners (AMD EPYC 9V74, 4 logical processors), every window 1280x800 at scale 1
([run](https://github.com/lextm/wpf-crossplat-bench/actions/runs/51694954152)). Nothing here says how the stacks compare on
a Windows machine with a GPU.

**OpenAvalon has two columns.** By default it draws on Windows with Microsoft's own renderer (MIL, `wpfgfx_cor3.dll`). ProGPU
runs there only with `OPENAVALON_WINDOWS_MANAGED_RENDERER=1`.

| CPU ms | Microsoft's WPF | OpenAvalon, default (MIL) | WPF NT | OpenAvalon, ProGPU |
|---|---:|---:|---:|---:|
| `editor-type` | 1.8 | 2.4 | 1.3 | 106 |
| `editor-caret` | 0.6 | 0.6 | 0.5 | 90.0 |
| `editor-scroll` | 22.6 | 22.6 | 5.0 | 124 |
| `form-hover` | 0.8 | 0.8 | 3.3 | 160 |
| `grid-scroll` | 67.4 | 60.8 | 126 | 466 |
| `shapes` | 39.1 | 39.1 | 44.6 | 670 |
| `fullwindow` | 91.8 | 91.6 | 89.7 | 1447 |
| `effects` | 231 | 231 | 531 | 735 |

| Idle and startup | Microsoft's WPF | OpenAvalon, default (MIL) | WPF NT | OpenAvalon, ProGPU |
|---|---:|---:|---:|---:|
| CPU ms per second, idle | 0.1 | 0.1 | 0.1 | 10.8 |
| Private working set MB, idle | 25 | 32 | 35 | 53 |
| Startup ms | 387 | 809 | 764 | 4756 |

- **Microsoft's WPF and OpenAvalon's default** have the same renderer and nearly the same cost. OpenAvalon takes about twice
  as long to start.
- **WPF NT against Microsoft's WPF:** it needs less than a quarter of the CPU time to scroll the editor. It needs 1.9 times as much for
  the grid, 2.3 times for effects and about 4 times for a control's background. The rest is close.
- **ProGPU is the slowest in every scenario,** also at rest (8.6 to 13.8 ms per second). Both it and Microsoft's WPF load
  Direct3D's software driver (WARP), Microsoft's through Direct3D 9 and ProGPU through Direct3D 12, so having to use a
  software driver does not explain the difference on its own.
- ProGPU's four slowest scenarios contain only 21 to 45 changes per process, and 15 to 55 ms per change of the JIT
  compiler's work. Read them as orders of magnitude. Startup varied widely between processes, from 1.6 to 8.1 s for ProGPU
  and from 0.4 to 2.1 s for Microsoft's WPF.

## What is measured

`src/Shared` holds the scenarios. They use only WPF's public API; the stacks differ only in `Probe.cs`, which finds out
when the window has presented a frame. A run is one process and one scenario: it changes the view, waits for the next
presented frame, and repeats. The stacks take turns on the same machine, and who goes first changes every round.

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

- **The runners have no GPU.** On Linux, OpenAvalon's WebGPU renderer then runs on llvmpipe, Mesa's software Vulkan driver, which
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
- **On Windows** the two columns that leave out the software GPU do not work: its threads have no names to tell them by. CPU
  time there is the threads' processor cycles divided by a rate measured at the start, because Windows' own CPU times
  advance in steps of about 16 ms.
- **Microsoft's renderer has no frame counter to read.** The benchmark waits for it with an internal method of WPF,
  `MediaContext.CompleteRender`, which returns after the frame has been presented. A separate pass with WPF's own trace
  events found [exactly one presented frame per change](data/windows/preview.217/wpf-trace-events.md) in all eight scenarios.
  The wait may shorten the latency, so compare CPU times.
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

## On Windows

`run-windows.ps1` runs the same scenarios on Microsoft's WPF, WPF NT and OpenAvalon with each of its two renderers. The
workflow "Benchmark on Windows" does this on one of GitHub's runners. It is started by hand only.

```powershell
foreach ($stack in "OpenAvalon", "WpfNt", "Wpf") { dotnet build "src/$stack" -c Release }
./scripts/run-windows.ps1 -Rounds 5 -Results results -Size 1280x800
python scripts/summarize.py results
```

- A run fails if its window does not have the size that was asked for.
- The fonts are Arial and, in the code view, Consolas instead of DejaVu Sans and DejaVu Sans Mono.
- `trace-wpf.ps1` counts the frames of Microsoft's WPF with its trace events. It needs an administrator.

## On a Mac

`run-macos.sh` runs the same scenarios in AppKit windows on the machine's own GPU. The workflow
"Benchmark on macOS" does the same on one of GitHub's macOS runners, a virtual machine with a virtual GPU. It is started
by hand only, and none of the results above come from it.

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
