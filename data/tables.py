#!/usr/bin/env python3
"""Prints the tables of README.md's "Results" from the raw results in data/: medians over five processes,
over three for the idle window.

Usage: tables.py
"""
import collections
import json
import pathlib
import statistics

DATA = pathlib.Path(__file__).resolve().parent
SCENARIOS = ("editor-type", "editor-caret", "editor-scroll", "form-hover", "grid-scroll", "shapes", "fullwindow", "effects")
JOBS = ("1280x800-ubuntu-24.04", "1280x800-ubuntu-24.04-arm", "2560x1440-ubuntu-24.04", "2560x1440-ubuntu-24.04-arm")
JIT = ".NET Tiered Com"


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


def jit(run):
    return per_change(run, run["thread_cpu_ms"].get(JIT, 0))


def median(groups, stack, scenario, value):
    return statistics.median(value(run) for run in groups[stack, scenario])


def startup(groups, stack):
    return statistics.median(run["startup_ms"] for (name, _), runs in groups.items() if name == stack for run in runs)


def row(*cells):
    print("| " + " | ".join(cells) + " |")


def number(value):
    return f"{value:.0f}" if value >= 100 else f"{value:.1f}"


def mac():
    old, new, nt = (load(DATA / "mac" / f"{name}.jsonl") for name in ("preview.208", "preview.213", "wpf-nt"))
    stacks = ((old, "OpenAvalon"), (new, "OpenAvalon"), (nt, "WPF-NT"))
    cycle = lambda run: per_change(run, run["wall_ms"])
    gpu = lambda run: per_change(run, run["gpu_ms"])
    memory = lambda run: run["pss_mb"]
    print("| Scenario | CPU ms: preview.208 | preview.213 (GPU ms) | WPF NT | Whole cycle ms: preview.213 | WPF NT | MB: preview.208 | preview.213 | WPF NT |")
    print("|---|---:|---:|---:|---:|---:|---:|---:|---:|")
    for scenario in SCENARIOS:
        row(f"`{scenario}`", number(median(old, "OpenAvalon", scenario, cpu)),
            f"{number(median(new, 'OpenAvalon', scenario, cpu))} (+{median(new, 'OpenAvalon', scenario, gpu):.1f})",
            number(median(nt, "WPF-NT", scenario, cpu)),
            number(median(new, "OpenAvalon", scenario, cycle)), number(median(nt, "WPF-NT", scenario, cycle)),
            *(f"{median(groups, stack, scenario, memory):.0f}" for groups, stack in stacks))
    print("\n| | preview.208 | preview.213 | WPF NT |\n|---|---:|---:|---:|")
    # The idle runs in mac/ rested for only five seconds; mac-idle/ replaces them.
    rested = [(load(DATA / "mac-idle" / f"{name}.jsonl"), stack) for name, (_, stack) in zip(("preview.208", "preview.213", "wpf-nt"), stacks)]
    row("CPU ms per second, idle", *(number(median(groups, stack, "idle", cpu)) for groups, stack in rested))
    row("M instructions per second, idle",
        *(number(median(groups, stack, "idle", lambda run: per_change(run, run["instructions_m"]))) for groups, stack in rested))
    row("Memory MB, idle", *(f"{median(groups, stack, 'idle', memory):.0f}" for groups, stack in rested))
    row("Startup ms, 45 runs", *(f"{startup(groups, stack):.0f}" for groups, stack in stacks))


def linux():
    runs = {(version, job): load(DATA / "linux" / f"preview.{version}" / f"{job}.jsonl") for version in ("208", "213") for job in JOBS}
    new = [runs["213", job] for job in JOBS]
    print("| CPU ms: OpenAvalon preview.213 / WPF NT | x64, 1280x800 | Arm, 1280x800 | x64, 2560x1440 | Arm, 2560x1440 |")
    print("|---|---:|---:|---:|---:|")
    for scenario in SCENARIOS:
        row(f"`{scenario}`", *(f"{number(median(groups, 'OpenAvalon', scenario, cpu))} / {number(median(groups, 'WPF-NT', scenario, cpu))}" for groups in new))
    print("\n| Idle and startup: preview.208 / preview.213 / WPF NT | x64, 1280x800 | Arm, 1280x800 | x64, 2560x1440 | Arm, 2560x1440 |")
    print("|---|---:|---:|---:|---:|")
    three = lambda value, form: (f"{form(value(runs['208', job], 'OpenAvalon'))} / {form(value(runs['213', job], 'OpenAvalon'))} / {form(value(runs['213', job], 'WPF-NT'))}" for job in JOBS)
    whole = lambda value: f"{value:.0f}"
    # No idle CPU time: these runs rested for only five seconds, so it is mostly the JIT's. See README.md.
    row("Memory MB, idle", *three(lambda groups, stack: median(groups, stack, "idle", lambda run: run["pss_mb"]), whole))
    row("Startup, times WPF NT's in the same job",
        *(" / ".join(f"{startup(runs[version, job], 'OpenAvalon') / startup(runs[version, job], 'WPF-NT'):.1f}" for version in ("208", "213")) + " / 1" for job in JOBS))


def container():
    print("| CPU ms per second (JIT) | OpenAvalon preview.213 | WPF NT |")
    print("|---|---:|---:|")
    for name, rest in (("rest-5s", "Rested for 5 s, as before"), ("rest-30s", "Warmed up, rested for 30 s")):
        groups = load(DATA / "container-idle" / f"{name}.jsonl")
        row(rest, *(f"{median(groups, stack, 'idle', cpu):.2f} ({median(groups, stack, 'idle', jit):.2f})" for stack in ("OpenAvalon", "WPF-NT")))


if __name__ == "__main__":
    print("### Mac with a GPU\n")
    mac()
    print("\n### Linux without a GPU\n")
    linux()
    print("\n### The idle window, before and after the correction\n")
    container()
