# Raw results

One line of JSON per process, as the benchmark wrote it. `python3 data/tables.py` turns them into the tables of the main README.

| Files | What | From |
|---|---|---|
| `linux/preview.208/` | OpenAvalon 12.0.0-preview.208 and WPF NT, one file per job | [Run 51393558872](https://github.com/lextm/wpf-crossplat-bench/actions/runs/51393558872), commit `d11e523` |
| `linux/preview.213/` | OpenAvalon 12.0.0-preview.213 and WPF NT, one file per job | [Run 51482578984](https://github.com/lextm/wpf-crossplat-bench/actions/runs/51482578984), commit `b68a884` |
| `linux/preview.217/` | OpenAvalon 12.0.0-preview.217 and WPF NT, one file per job | [Run 51671005805](https://github.com/lextm/wpf-crossplat-bench/actions/runs/51671005805), commit `262b68f` |
| `windows/preview.217/` | OpenAvalon 12.0.0-preview.217 with each of its two renderers, WPF NT and Microsoft's WPF; and the frames of Microsoft's WPF from its trace events | [Run 51694954152](https://github.com/lextm/wpf-crossplat-bench/actions/runs/51694954152), commit `d5179a7` |
| `mac/` | Both previews and WPF NT, taking turns, five rounds | Apple M1 Pro, macOS 27.3, 2026-12-23 |
| `mac-217/` | preview.217 and WPF NT, taking turns, five rounds, with the corrected idle method | The same Mac, 2026-12-24 |
| `mac-idle/` | The three of `mac/`, only `idle`, with the corrected method, three rounds | The same Mac, 2026-12-24 |
| `container-idle/` | preview.213 and WPF NT, only `idle`, with the old method (`rest-5s`) and the corrected one (`rest-30s`) | A Linux container (Arm, 4 cores) on the same Mac, 2026-12-23 |

**Do not use the CPU time of the `idle` lines in `linux/preview.208/`, `linux/preview.213/` and `mac/`.** Those windows
rested for only five seconds, so the numbers contain the JIT compiler's work on code from the start and from the measurement
itself. The lines are kept as they were measured; `tables.py` takes only the startup time from them.

- WPF NT is 1.0.0-preview.13 everywhere. The field `version` is what the assembly says of itself, not the package version.
- The Mac files come from the same programs as `scripts/run-macos.sh` starts, but from scripts that ran several
  versions in turn and took no screenshots.
- `thread_cpu_ms` is per thread over the whole measurement; divide by `steps`, or by the seconds of `wall_ms` for `idle`.
- In the Windows file the field `stack` is `OpenAvalon` for OpenAvalon with ProGPU and `OpenAvalon-MIL` for its default there.
- `pss_mb` is the proportional set size on Linux, the physical footprint on the Mac and the private working set on Windows. `latency_p50_ms` is not comparable
  between the stacks on the Mac; use `wall_ms` divided by `steps`.
- GitHub deletes the runs' own artifacts, with the logs and screenshots, after 90 days.
