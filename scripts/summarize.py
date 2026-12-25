#!/usr/bin/env python3
"""Summarizes the results of run-wayland.sh or run-windows.ps1 as Markdown: medians over the rounds, and each stack's range.

Usage: summarize.py <results folder> [title]
"""
import collections
import json
import pathlib
import statistics
import sys

# Threads of Mesa's software Vulkan driver and of Windows' software Direct3D driver: the work a GPU does on a machine that has one.
SOFTWARE_GPU = ("llvmpipe", "lvp", "vk", "WSI", "[d3d10warp", "D3D10Warp")
# The runtime's background compiler: still busy after the warm-up in short runs, gone in a long session.
JIT = ".NET Tiered Com"
STACKS = ("OpenAvalon", "WPF-NT", "WPF", "OpenAvalon-MIL")
WINDOWS_ONLY = ("WPF", "OpenAvalon-MIL")


def is_software_gpu(thread):
    return thread.startswith(SOFTWARE_GPU)


def derive(run):
    """The numbers of one process, per change of the view (per second when idle)."""
    threads = run["thread_cpu_ms"]
    idle = run["scenario"] == "idle"
    unit = run["wall_ms"] / 1000 if idle else max(1, run["steps"])
    total = sum(threads.values())
    gpu = sum(ms for name, ms in threads.items() if is_software_gpu(name))
    jit = sum(ms for name, ms in threads.items() if name.startswith(JIT))
    return {
        "cpu": total / unit,
        "gpu": gpu / unit,
        "jit": jit / unit,
        "rest": (total - gpu - jit) / unit,
        "scene": run["apply_p50_ms"] + run["scene_p50_ms"],
        "latency": run["latency_p50_ms"],
        "p95": run["latency_p95_ms"],
        "frames": run["frames"] / unit,
        "alloc": run["allocated_kb"] / unit,
        "missed": run["missed"],
        "startup": run["startup_ms"],
        "pss": run["pss_mb"],
    }


def cell(values, digits=1):
    if not values:
        return "failed"
    middle = statistics.median(values)
    return f"{middle:.{digits}f} ({min(values):.{digits}f}-{max(values):.{digits}f})"


def main():
    folder = pathlib.Path(sys.argv[1])
    runs = [json.loads(path.read_text()) for path in sorted(folder.glob("*.json"))]
    groups = collections.defaultdict(list)
    for run in runs:
        groups[run["scenario"], run["stack"]].append(run)
    scenarios = list(dict.fromkeys(run["scenario"] for run in runs))
    stacks = [stack for stack in STACKS if stack not in WINDOWS_ONLY or any(run["stack"] == stack for run in runs)]

    print(f"## {sys.argv[2] if len(sys.argv) > 2 else folder}\n")
    for stack in stacks:
        of_stack = [run for run in runs if run["stack"] == stack]
        if of_stack:
            sizes = sorted({(run["width"], run["height"]) for run in of_stack})
            print(f"- {stack}: {of_stack[0]['version']}, .NET {of_stack[0]['runtime']}, window {sizes}, {len(of_stack)} runs")
            for renderer in sorted({run["renderer"] for run in of_stack if run.get("renderer")}):
                print(f"  - draws with: {renderer}")
    print("\nMedian (minimum-maximum) over the rounds, per change of the view; idle is per second.\n")
    print("| Scenario | Stack | CPU ms | of it software GPU | of it JIT | CPU without both | Change + scene ms | Latency p50 ms | p95 ms | Frames | Alloc KB | Missed |")
    print("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for scenario in scenarios:
        for stack in stacks:
            rows = [derive(run) for run in groups[scenario, stack]]
            column = lambda key, digits=1: cell([row[key] for row in rows], digits)
            print(f"| {scenario} | {stack} | {column('cpu')} | {column('gpu')} | {column('jit')} | {column('rest')} | {column('scene') if stack == 'OpenAvalon' else '-'} | {column('latency')} "
                  f"| {column('p95')} | {column('frames', 2)} | {column('alloc', 0)} | {sum(row['missed'] for row in rows)} |")
    print("\n| Stack | Startup ms, all runs | Private memory MB, idle (PSS on Linux) |\n|---|---:|---:|")
    for stack in stacks:
        startup = [run["startup_ms"] for run in runs if run["stack"] == stack]
        print(f"| {stack} | {cell(startup, 0)} | {cell([run['pss_mb'] for run in groups['idle', stack]], 0)} |")

    print("\n<details><summary>CPU ms by thread, all rounds of a scenario</summary>\n")
    for scenario in scenarios:
        for stack in stacks:
            threads = collections.Counter()
            for run in groups[scenario, stack]:
                threads.update(run["thread_cpu_ms"])
            top = ", ".join(f"{name} {ms:.0f}{' [gpu]' if is_software_gpu(name) else ''}" for name, ms in threads.most_common(8))
            print(f"- {scenario}, {stack}: {top}")
    print("\n</details>")


if __name__ == "__main__":
    main()
