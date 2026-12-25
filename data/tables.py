#!/usr/bin/env python3
"""Prints the tables of README.md's "Results" from the raw results in data/: medians over five processes,
over three for the idle window of preview.208 and preview.213 on the Mac.

Usage: tables.py
"""
import collections
import json
import pathlib
import statistics

DATA = pathlib.Path(__file__).resolve().parent
SCENARIOS = ("editor-type", "editor-caret", "editor-scroll", "form-hover", "grid-scroll", "shapes", "fullwindow", "effects")
JOBS = ("1280x800-ubuntu-24.04", "1280x800-ubuntu-24.04-arm", "2560x1440-ubuntu-24.04", "2560x1440-ubuntu-24.04-arm")


def load(path):
    groups = collections.defaultdict(list)
    for line in path.read_text().splitlines():
        run = json.loads(line)
        groups[run["stack"], run["scenario"]].append(run)
    return groups


def per_change(run, value):
    """Per change of the view; per second when idle."""
    return value / (run["wall_ms"] / 1000 if run["scenario"] == "idle" else run["steps"])


def cpu(run):
    return per_change(run, sum(run["thread_cpu_ms"].values()))


def median(groups, stack, scenario, value):
    return statistics.median(value(run) for run in groups[stack, scenario])


def startup(groups, stack):
    return statistics.median(run["startup_ms"] for (name, _), runs in groups.items() if name == stack for run in runs)


def row(*cells):
    print("| " + " | ".join(cells) + " |")


def number(value):
    return f"{value:.0f}" if value >= 100 else f"{value:.1f}"


def mac():
    new, nt = (load(DATA / "mac-217" / f"{name}.jsonl") for name in ("preview.217", "wpf-nt"))
    cycle = lambda run: per_change(run, run["wall_ms"])
    gpu = lambda run: per_change(run, run["gpu_ms"])
    memory = lambda run: run["pss_mb"]
    print("| Scenario | CPU ms: OpenAvalon (GPU ms) | WPF NT | Whole cycle ms: OpenAvalon | WPF NT | MB: OpenAvalon | WPF NT |")
    print("|---|---:|---:|---:|---:|---:|---:|")
    for scenario in SCENARIOS:
        row(f"`{scenario}`", f"{number(median(new, 'OpenAvalon', scenario, cpu))} (+{median(new, 'OpenAvalon', scenario, gpu):.1f})",
            number(median(nt, "WPF-NT", scenario, cpu)),
            number(median(new, "OpenAvalon", scenario, cycle)), number(median(nt, "WPF-NT", scenario, cycle)),
            *(f"{median(groups, stack, scenario, memory):.0f}" for groups, stack in ((new, "OpenAvalon"), (nt, "WPF-NT"))))
    # The idle runs in mac/ rested for only five seconds; mac-idle/ replaces them.
    rested = [(load(DATA / "mac-idle" / f"{name}.jsonl"), "OpenAvalon") for name in ("preview.208", "preview.213")] + [(new, "OpenAvalon"), (nt, "WPF-NT")]
    print("\n| | preview.208 | preview.213 | preview.217 | WPF NT |\n|---|---:|---:|---:|---:|")
    row("CPU ms per second, idle", *(number(median(groups, stack, "idle", cpu)) for groups, stack in rested))
    row("M instructions per second, idle",
        *(number(median(groups, stack, "idle", lambda run: per_change(run, run["instructions_m"]))) for groups, stack in rested))
    row("Memory MB, idle", *(f"{median(groups, stack, 'idle', memory):.0f}" for groups, stack in rested))
    old = startup(load(DATA / "mac" / "wpf-nt.jsonl"), "WPF-NT")
    row("Startup, times WPF NT's in the same session",
        *(f"{startup(load(DATA / 'mac' / f'{name}.jsonl'), 'OpenAvalon') / old:.1f}" for name in ("preview.208", "preview.213")),
        f"{startup(new, 'OpenAvalon') / startup(nt, 'WPF-NT'):.1f}", "1")


def linux():
    runs = {(version, job): load(DATA / "linux" / f"preview.{version}" / f"{job}.jsonl") for version in ("213", "217") for job in JOBS}
    new = [runs["217", job] for job in JOBS]
    both = lambda scenario, value, form: (f"{form(median(groups, 'OpenAvalon', scenario, value))} / {form(median(groups, 'WPF-NT', scenario, value))}" for groups in new)
    print("| CPU ms: OpenAvalon / WPF NT | x64, 1280x800 | Arm, 1280x800 | x64, 2560x1440 | Arm, 2560x1440 |")
    print("|---|---:|---:|---:|---:|")
    for scenario in SCENARIOS:
        row(f"`{scenario}`", *both(scenario, cpu, number))
    print("\n| Idle and startup | x64, 1280x800 | Arm, 1280x800 | x64, 2560x1440 | Arm, 2560x1440 |")
    print("|---|---:|---:|---:|---:|")
    row("CPU ms per second, idle: OpenAvalon / WPF NT", *both("idle", cpu, lambda value: f"{value:.2f}"))
    row("Memory MB, idle: OpenAvalon / WPF NT", *both("idle", lambda run: run["pss_mb"], lambda value: f"{value:.0f}"))
    row("Startup, times WPF NT's in the same job: preview.213 / preview.217",
        *(" / ".join(f"{startup(runs[version, job], 'OpenAvalon') / startup(runs[version, job], 'WPF-NT'):.1f}" for version in ("213", "217")) for job in JOBS))


def windows():
    runs = load(DATA / "windows" / "preview.217" / "1280x800-windows-2025.jsonl")
    stacks = ("WPF", "OpenAvalon-MIL", "WPF-NT", "OpenAvalon")
    print("| CPU ms | Microsoft's WPF | OpenAvalon, default (MIL) | WPF NT | OpenAvalon, ProGPU |")
    print("|---|---:|---:|---:|---:|")
    for scenario in SCENARIOS:
        row(f"`{scenario}`", *(number(median(runs, stack, scenario, cpu)) for stack in stacks))
    print("\n| Idle and startup | Microsoft's WPF | OpenAvalon, default (MIL) | WPF NT | OpenAvalon, ProGPU |")
    print("|---|---:|---:|---:|---:|")
    row("CPU ms per second, idle", *(number(median(runs, stack, "idle", cpu)) for stack in stacks))
    row("Private working set MB, idle", *(f"{median(runs, stack, 'idle', lambda run: run['pss_mb']):.0f}" for stack in stacks))
    row("Startup ms", *(f"{startup(runs, stack):.0f}" for stack in stacks))


if __name__ == "__main__":
    print("### Mac with a GPU\n")
    mac()
    print("\n### Linux without a GPU\n")
    linux()
    print("\n### Windows without a GPU\n")
    windows()
