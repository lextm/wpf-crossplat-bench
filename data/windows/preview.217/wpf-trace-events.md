# Frames of Microsoft's WPF, from its own trace events

Written by `scripts/trace-wpf.ps1`, one process per scenario, in the same job as `1280x800-windows-2025.jsonl`.

| Scenario | Changes | Drawing passes per change | Presents per change | Drawing ms per change | Presenting ms per change |
|---|---:|---:|---:|---:|---:|
| editor-type | 200 | 2.00 | 1.00 | 0.84 | 0.12 |
| editor-caret | 200 | 1.99 | 1.00 | 0.11 | 0.12 |
| editor-scroll | 200 | 1.99 | 1.00 | 7.01 | 0.18 |
| form-hover | 200 | 2.00 | 1.00 | 0.10 | 0.12 |
| grid-scroll | 200 | 2.00 | 1.00 | 23.27 | 0.68 |
| shapes | 200 | 1.92 | 1.00 | 6.93 | 0.81 |
| fullwindow | 200 | 1.81 | 1.00 | 21.23 | 1.31 |
| effects | 128 | 1.94 | 1.00 | 61.26 | 0.45 |
