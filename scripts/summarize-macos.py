#!/usr/bin/env python3
"""Summarizes the results of run-macos.sh as Markdown: medians over the rounds, and each stack's range.

Usage: summarize-macos.py <results folder>
"""
import collections
import json
import pathlib
import statistics
import sys

STACKS = ("OpenAvalon", "WPF-NT")


def derive(run):
    """Per change of the view; per second when idle. The waiting thread of the benchmark is not included."""
    threads = run["thread_cpu_ms"]
    unit = run["wall_ms"] / 1000 if run["scenario"] == "idle" else max(1, run["steps"])
    return {
        "cpu": sum(threads.values()) / unit,
        "ui": threads.get("(ui)", 0) / unit,
        "instructions": run["instructions_m"] / unit,
        "gpu": run["gpu_ms"] / unit,
        "cycle": run["wall_ms"] / unit,
        "latency": run["latency_p50_ms"],
        "frames": run["frames"] / unit,
        "missed": run["missed"],
    }


def cell(values, digits=1):
    return f"{statistics.median(values):.{digits}f} ({min(values):.{digits}f}-{max(values):.{digits}f})" if values else "failed"


def main():
    runs = [json.loads(path.read_text()) for path in sorted(pathlib.Path(sys.argv[1]).glob("*.json"))]
    groups = collections.defaultdict(list)
    for run in runs:
        groups[run["scenario"], run["stack"]].append(run)
    print("| Scenario | Stack | Runs | CPU ms | UI thread ms | M instructions | GPU ms | Whole cycle ms | Frame counted after ms | Frames | Missed |")
    print("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for scenario in dict.fromkeys(run["scenario"] for run in runs):
        for stack in STACKS:
            rows = [derive(run) for run in groups[scenario, stack]]
            column = lambda key, digits=1: cell([row[key] for row in rows], digits)
            print(f"| {scenario} | {stack} | {len(rows)} | {column('cpu')} | {column('ui')} | {column('instructions')} | {column('gpu', 2)} "
                  f"| {column('cycle')} | {column('latency')} | {column('frames', 2)} | {sum(row['missed'] for row in rows)} |")
    print("\n| Stack | Startup ms, all runs | Footprint MB, idle | Window, scale |\n|---|---:|---:|---|")
    for stack in STACKS:
        own = [run for run in runs if run["stack"] == stack]
        sizes = sorted({(run["width"], run["height"], run["dpi_scale"]) for run in own})
        print(f"| {stack} | {cell([run['startup_ms'] for run in own], 0)} | {cell([run['pss_mb'] for run in groups['idle', stack]], 0)} | {sizes} |")
    print()
    for (scenario, stack), group in groups.items():
        threads = collections.Counter()
        for run in group:
            threads.update(run["thread_cpu_ms"])
        print(f"- {scenario}, {stack}: " + ", ".join(f"{name} {ms:.0f}" for name, ms in threads.most_common(6)))


if __name__ == "__main__":
    main()
