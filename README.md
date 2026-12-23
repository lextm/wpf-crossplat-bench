# wpf-crossplat-bench

The same WPF code on two cross-platform WPF stacks, measured side by side on Linux Wayland in GitHub Actions:

- [OpenAvalon](https://github.com/lextudio/openavalon) (LibreWPF on ProGPU, a WebGPU renderer)
- [WPF NT](https://github.com/iceteagroup/WPF-NT) (a managed CPU renderer)

The author of this repository also maintains OpenAvalon. The scenarios, the raw results and the screenshots of every run
are public so that anyone can check or repeat them.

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

## Reading the results

- **The runners have no GPU.** OpenAvalon's WebGPU renderer then runs on llvmpipe, Mesa's software Vulkan driver, which
  does the GPU's work on the CPU. Two columns bound what is left on the CPU of a machine with a GPU:
  - "CPU without both" leaves out llvmpipe's worker threads and the JIT. It is too high, because Mesa also draws on the
    thread that submits (vertices, set-up).
  - "Change + scene" is the median time of the change itself plus ProGPU's own timers for compiling the scene and filling
    its buffers. It is too low, because encoding, the real driver, layout and data binding after the change are not in it.
    `effects` is the exception: its offscreen passes may be submitted, and so drawn by Mesa, while the scene is compiled.
- **CPU time per change** is the main number. Latency also contains the compositor's 240 Hz frame callbacks and up to
  0.2 ms of polling.
- WPF NT counts a frame when it is rendered, OpenAvalon when it is presented.
- Hosted runners differ from run to run. Compare the two stacks within one job, not numbers of different jobs.

## Running it

```sh
dotnet build src/OpenAvalon -c Release
dotnet build src/WpfNt -c Release
./scripts/run-wayland.sh 1280x800 5 results
python3 scripts/summarize.py results
```
