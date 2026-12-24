# wpf-crossplat-bench

The same WPF code on two cross-platform WPF stacks, measured side by side on Linux Wayland in GitHub Actions, and by
hand on a Mac with a real GPU:

- [OpenAvalon](https://github.com/lextudio/openavalon) (LibreWPF on ProGPU, a WebGPU renderer)
- [WPF NT](https://github.com/iceteagroup/WPF-NT) (a managed CPU renderer)

The author of this repository also maintains OpenAvalon. The scenarios, and the raw results and
screenshots of every run in GitHub Actions, are public so that anyone can check or repeat them.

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
| `idle` | Nothing, for five seconds |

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
