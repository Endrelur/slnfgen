#!/usr/bin/env python3
"""Renders the benchmark and accuracy statistics: SVG charts, marked table blocks and --check. Standard library only.

The single source of the numbers is docs/data/statistics.json. This script checks that file against the schema below,
writes docs/img/timing.svg and docs/img/accuracy.svg, and replaces the text between statistics marker pairs in the
documents. It never changes anything outside a marker pair. The spec is
openspec/changes/benchmark-statistics/specs/statistics.md.

Usage:
  scripts/render-statistics.py [--check] [--data FILE] [--fixtures FILE] [--images DIR] [--document FILE ...]

  --check            write nothing; print each generated file that differs, exit 1 if any differs
  --data FILE        the data file (default docs/data/statistics.json)
  --fixtures FILE    the pins (default fixtures.json); each repository commit must equal its pin
  --images DIR       where the SVG charts go (default docs/img)
  --document FILE    a document with marker pairs (default README.md and docs/benchmarks.md; may be repeated)

Exit status: 0 done (or --check found nothing to change), 1 --check found a difference, 2 refused (the data file or a
document is invalid, or the data file does not exist yet).

Schema, schemaVersion 1. Every object allows only the fields listed here; a field that is not listed is refused.
  top:          schemaVersion (1), collectedOn (YYYY-MM-DD), generatedBy, tool, machine, provenance, repositories,
                and an optional readme (text)
  tool:         version, commit (40 lowercase hex), buildConfiguration, runtime
  machine:      cpu, cores, threads, memoryGiB, os, dotnetSdk
  provenance:   collector {script, commit}, warmUpRuns, recordedRuns, howToRepeat
  repositories: a non-empty list of {name, url, commit, solution, projectCount, timing, accuracy}
  timing:       single, parallelAuto and parallel4, each {medianMs, minMs, maxMs, runs, runsMs, command}
                with 0 <= minMs <= medianMs <= maxMs, runsMs holding one value per run, and the three summary values
                equal to the median, minimum and maximum of runsMs (to 0.005 ms)
  accuracy:     {samples, method, sampledProjects, projectsWithMiss, groundTruthProjects, missedProjects,
                controlProjectsWithMiss}; samples is a list of {path, role} with role affected or control
"""
import argparse
import datetime
import json
import math
import os
import re
import statistics
import sys
from pathlib import Path
from xml.sax.saxutils import escape as xml_escape

SCHEMA_VERSION = 1
EXIT_OK = 0
EXIT_DIFFERS = 1
EXIT_REFUSED = 2

REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_DATA = REPO_ROOT / "docs" / "data" / "statistics.json"
DEFAULT_FIXTURES = REPO_ROOT / "fixtures.json"
DEFAULT_IMAGES = REPO_ROOT / "docs" / "img"
DEFAULT_DOCUMENTS = [REPO_ROOT / "README.md", REPO_ROOT / "docs" / "benchmarks.md"]
DATA_LABEL = "docs/data/statistics.json"

MODES = ("single", "parallelAuto", "parallel4")
METHODS = ("msbuild-evaluated", "static-upper-bound")
ROLES = ("affected", "control")
MEDIAN_TOLERANCE_MS = 0.005

SHA_PATTERN = re.compile(r"[0-9a-f]{40}")
NAME_PATTERN = re.compile(r"[a-z0-9][a-z0-9-]*")
DATE_PATTERN = re.compile(r"[0-9]{4}-[0-9]{2}-[0-9]{2}")

TOP_REQUIRED = ("schemaVersion", "collectedOn", "generatedBy", "tool", "machine", "provenance", "repositories")
TOP_OPTIONAL = ("readme",)
TOOL_KEYS = ("version", "commit", "buildConfiguration", "runtime")
MACHINE_KEYS = ("cpu", "cores", "threads", "memoryGiB", "os", "dotnetSdk")
PROVENANCE_KEYS = ("collector", "warmUpRuns", "recordedRuns", "howToRepeat")
COLLECTOR_KEYS = ("script", "commit")
REPOSITORY_KEYS = ("name", "url", "commit", "solution", "projectCount", "timing", "accuracy")
MODE_KEYS = ("medianMs", "minMs", "maxMs", "runs", "runsMs", "command")
ACCURACY_KEYS = (
    "samples", "method", "sampledProjects", "projectsWithMiss", "groundTruthProjects", "missedProjects",
    "controlProjectsWithMiss",
)
SAMPLE_KEYS = ("path", "role")

# Marks a field that is absent. check_object reports absent required fields once; the other checks skip them.
MISSING = object()


def field(obj, key):
    """Returns the value of a field, or MISSING when the object has no such field."""
    return obj.get(key, MISSING)


def child_path(parent, key):
    """Returns the JSON path of an object field."""
    return f"{parent}.{key}"


def item_path(parent, index):
    """Returns the JSON path of a list item."""
    return f"{parent}[{index}]"


def is_number(value):
    """Tells whether a value is a finite JSON number, and not a boolean."""
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


def is_whole(value):
    """Tells whether a value is a JSON whole number, and not a boolean."""
    return isinstance(value, int) and not isinstance(value, bool)


def add_problem(problems, json_path, message):
    """Records one problem with the JSON path where it was found."""
    problems.append(f"{json_path}: {message}")


def check_object(problems, value, json_path, required, optional=()):
    """Checks that a value is an object with the required fields and no field outside the schema."""
    if not isinstance(value, dict):
        add_problem(problems, json_path, "must be an object")
        return False
    for key in required:
        if key not in value:
            add_problem(problems, child_path(json_path, key), "is required")
    allowed = set(required) | set(optional)
    for key in value:
        if key not in allowed:
            add_problem(problems, child_path(json_path, key), "is not a known field")
    return True


def check_text(problems, value, json_path):
    """Checks that a field is a text that is not empty."""
    if value is MISSING:
        return
    if not isinstance(value, str) or value.strip() == "":
        add_problem(problems, json_path, f"must be a non-empty text, found {value!r}")


def check_https_url(problems, value, json_path):
    """Checks that a field is an https address."""
    if value is MISSING:
        return
    if not isinstance(value, str) or not value.startswith("https://"):
        add_problem(problems, json_path, f"must be an https address, found {value!r}")


def check_integer(problems, value, json_path, minimum):
    """Checks that a field is a whole number at or above the minimum."""
    if value is MISSING:
        return
    if not is_whole(value):
        add_problem(problems, json_path, f"must be a whole number, found {value!r}")
    elif value < minimum:
        add_problem(problems, json_path, f"must be at least {minimum}, found {value}")


def check_number(problems, value, json_path, minimum):
    """Checks that a field is a finite number at or above the minimum."""
    if value is MISSING:
        return
    if not is_number(value):
        add_problem(problems, json_path, f"must be a finite number, found {value!r}")
    elif value < minimum:
        add_problem(problems, json_path, f"must be at least {minimum}, found {value}")


def check_sha(problems, value, json_path):
    """Checks that a field is a full commit SHA: 40 lowercase hexadecimal characters. Returns whether it is one."""
    if value is MISSING:
        return False
    if not isinstance(value, str) or SHA_PATTERN.fullmatch(value) is None:
        add_problem(problems, json_path, f"must be 40 lowercase hexadecimal characters, found {value!r}")
        return False
    return True


def check_choice(problems, value, json_path, choices):
    """Checks that a field is one of the allowed choices."""
    if value is MISSING:
        return
    if value not in choices:
        add_problem(problems, json_path, f"must be one of {', '.join(choices)}, found {value!r}")


def check_schema_version(problems, value):
    """Checks that the file declares the one schema version this renderer reads."""
    if value is MISSING:
        return
    if not is_whole(value) or value != SCHEMA_VERSION:
        add_problem(problems, "$.schemaVersion",
                    f"must be {SCHEMA_VERSION}, the only version this renderer reads; found {value!r}")


def check_collected_on(problems, value):
    """Checks that the collection date is a real calendar date written YYYY-MM-DD."""
    if value is MISSING:
        return
    try:
        if not isinstance(value, str) or DATE_PATTERN.fullmatch(value) is None:
            raise ValueError(value)
        datetime.date.fromisoformat(value)
    except ValueError:
        add_problem(problems, "$.collectedOn", f"must be a date written YYYY-MM-DD, found {value!r}")


def check_tool(problems, tool):
    """Checks the tool block: the version and commit of the CLI that was measured."""
    if check_object(problems, tool, "$.tool", TOOL_KEYS):
        check_text(problems, field(tool, "version"), "$.tool.version")
        check_sha(problems, field(tool, "commit"), "$.tool.commit")
        check_text(problems, field(tool, "buildConfiguration"), "$.tool.buildConfiguration")
        check_text(problems, field(tool, "runtime"), "$.tool.runtime")


def check_machine(problems, machine):
    """Checks the machine block: the facts a reader needs to compare numbers."""
    if check_object(problems, machine, "$.machine", MACHINE_KEYS):
        check_text(problems, field(machine, "cpu"), "$.machine.cpu")
        check_integer(problems, field(machine, "cores"), "$.machine.cores", 1)
        check_integer(problems, field(machine, "threads"), "$.machine.threads", 1)
        check_number(problems, field(machine, "memoryGiB"), "$.machine.memoryGiB", 0)
        check_text(problems, field(machine, "os"), "$.machine.os")
        check_text(problems, field(machine, "dotnetSdk"), "$.machine.dotnetSdk")


def check_provenance(problems, provenance):
    """Checks the provenance block: which collector ran, and how many runs it took."""
    if check_object(problems, provenance, "$.provenance", PROVENANCE_KEYS):
        collector = field(provenance, "collector")
        collector_path = "$.provenance.collector"
        if check_object(problems, collector, collector_path, COLLECTOR_KEYS):
            check_text(problems, field(collector, "script"), "$.provenance.collector.script")
            check_sha(problems, field(collector, "commit"), "$.provenance.collector.commit")
        check_integer(problems, field(provenance, "warmUpRuns"), "$.provenance.warmUpRuns", 0)
        check_integer(problems, field(provenance, "recordedRuns"), "$.provenance.recordedRuns", 1)
        check_text(problems, field(provenance, "howToRepeat"), "$.provenance.howToRepeat")


def check_mode_summary(problems, mode, json_path):
    """Checks the three summary times of one mode: each is a time, and min <= median <= max."""
    check_number(problems, field(mode, "medianMs"), child_path(json_path, "medianMs"), 0)
    check_number(problems, field(mode, "minMs"), child_path(json_path, "minMs"), 0)
    check_number(problems, field(mode, "maxMs"), child_path(json_path, "maxMs"), 0)
    median, minimum, maximum = (field(mode, key) for key in ("medianMs", "minMs", "maxMs"))
    if not (is_number(median) and is_number(minimum) and is_number(maximum)):
        return
    if minimum > median:
        add_problem(problems, child_path(json_path, "minMs"), f"must not be greater than medianMs ({median})")
    if maximum < median:
        add_problem(problems, child_path(json_path, "maxMs"), f"must not be less than medianMs ({median})")


def check_mode_runs(problems, mode, json_path):
    """Checks the recorded runs of one mode, and that the summary times are the statistics of those runs."""
    runs = field(mode, "runs")
    runs_ms = field(mode, "runsMs")
    runs_path = child_path(json_path, "runsMs")
    check_integer(problems, runs, child_path(json_path, "runs"), 1)
    if runs_ms is MISSING:
        return
    if not isinstance(runs_ms, list):
        add_problem(problems, runs_path, f"must be a list of times in milliseconds, found {runs_ms!r}")
        return
    for index, value in enumerate(runs_ms):
        check_number(problems, value, item_path(runs_path, index), 0)
    if is_whole(runs) and len(runs_ms) != runs:
        add_problem(problems, runs_path, f"must have one value per run ({runs}), found {len(runs_ms)}")
    if not runs_ms or not all(is_number(value) for value in runs_ms):
        return
    recomputed = {"medianMs": statistics.median(runs_ms), "minMs": min(runs_ms), "maxMs": max(runs_ms)}
    for key, expected in recomputed.items():
        stored = field(mode, key)
        if is_number(stored) and abs(stored - expected) > MEDIAN_TOLERANCE_MS:
            add_problem(problems, child_path(json_path, key),
                        f"must be the {key[:-2]} of runsMs ({expected}), found {stored}")


def check_mode(problems, mode, json_path):
    """Checks one timing mode: its summary, its recorded runs and the command that was timed."""
    if not check_object(problems, mode, json_path, MODE_KEYS):
        return
    check_mode_summary(problems, mode, json_path)
    check_mode_runs(problems, mode, json_path)
    check_text(problems, field(mode, "command"), child_path(json_path, "command"))


def check_timing(problems, timing, json_path):
    """Checks the timing block: one object for each of the three modes."""
    if check_object(problems, timing, json_path, MODES):
        for mode in MODES:
            check_mode(problems, timing[mode], child_path(json_path, mode))


def check_sample(problems, sample, json_path):
    """Checks one sampled project: its path and whether it is an affected project or a control."""
    if check_object(problems, sample, json_path, SAMPLE_KEYS):
        check_text(problems, field(sample, "path"), child_path(json_path, "path"))
        check_choice(problems, field(sample, "role"), child_path(json_path, "role"), ROLES)


def check_accuracy_counts(problems, accuracy, json_path):
    """Checks the counts of the accuracy block against each other, so that a miss cannot exceed its ground truth."""
    samples = accuracy["samples"]
    sampled = field(accuracy, "sampledProjects")
    with_miss = field(accuracy, "projectsWithMiss")
    ground_truth = field(accuracy, "groundTruthProjects")
    missed = field(accuracy, "missedProjects")
    control_miss = field(accuracy, "controlProjectsWithMiss")
    control_count = sum(1 for sample in samples if isinstance(sample, dict) and sample.get("role") == "control")
    if is_whole(sampled) and sampled != len(samples):
        add_problem(problems, child_path(json_path, "sampledProjects"),
                    f"must equal the number of samples ({len(samples)}), found {sampled}")
    if is_whole(sampled) and is_whole(with_miss) and with_miss > sampled:
        add_problem(problems, child_path(json_path, "projectsWithMiss"),
                    f"must not be greater than sampledProjects ({sampled}), found {with_miss}")
    if is_whole(ground_truth) and is_whole(missed) and missed > ground_truth:
        add_problem(problems, child_path(json_path, "missedProjects"),
                    f"must not be greater than groundTruthProjects ({ground_truth}), found {missed}")
    if is_whole(control_miss) and control_miss > control_count:
        add_problem(problems, child_path(json_path, "controlProjectsWithMiss"),
                    f"must not be greater than the number of control samples ({control_count}), found {control_miss}")


def check_accuracy(problems, accuracy, json_path):
    """Checks the accuracy block: the sample, the method, and the counts of projects found and missed."""
    if not check_object(problems, accuracy, json_path, ACCURACY_KEYS):
        return
    samples = field(accuracy, "samples")
    samples_path = child_path(json_path, "samples")
    if not isinstance(samples, list) or not samples:
        add_problem(problems, samples_path, "must be a non-empty list")
    else:
        for index, sample in enumerate(samples):
            check_sample(problems, sample, item_path(samples_path, index))
    check_choice(problems, field(accuracy, "method"), child_path(json_path, "method"), METHODS)
    check_integer(problems, field(accuracy, "sampledProjects"), child_path(json_path, "sampledProjects"), 1)
    check_integer(problems, field(accuracy, "projectsWithMiss"), child_path(json_path, "projectsWithMiss"), 0)
    check_integer(problems, field(accuracy, "groundTruthProjects"), child_path(json_path, "groundTruthProjects"), 1)
    check_integer(problems, field(accuracy, "missedProjects"), child_path(json_path, "missedProjects"), 0)
    check_integer(problems, field(accuracy, "controlProjectsWithMiss"),
                  child_path(json_path, "controlProjectsWithMiss"), 0)
    if isinstance(samples, list):
        check_accuracy_counts(problems, accuracy, json_path)


def check_pin(problems, name, commit, json_path, pins):
    """Checks that a repository is pinned in fixtures.json, and that its commit is the pinned commit."""
    if name not in pins:
        add_problem(problems, child_path(json_path, "name"), f"{name!r} is not pinned in fixtures.json")
        return
    pinned = pins[name].get("commit")
    if commit != pinned:
        add_problem(problems, child_path(json_path, "commit"),
                    f"must equal the pin in fixtures.json ({pinned}), found {commit}")


def check_repository(problems, repository, json_path, pins):
    """Checks one repository entry: its identity, its pin, its project count, its timing and its accuracy."""
    if not check_object(problems, repository, json_path, REPOSITORY_KEYS):
        return
    name = field(repository, "name")
    name_ok = isinstance(name, str) and NAME_PATTERN.fullmatch(name) is not None
    if not name_ok:
        add_problem(problems, child_path(json_path, "name"),
                    f"must be lowercase letters, digits and hyphens, found {name!r}")
    commit = field(repository, "commit")
    commit_ok = check_sha(problems, commit, child_path(json_path, "commit"))
    if name_ok and commit_ok:
        check_pin(problems, name, commit, json_path, pins)
    check_https_url(problems, field(repository, "url"), child_path(json_path, "url"))
    check_text(problems, field(repository, "solution"), child_path(json_path, "solution"))
    check_integer(problems, field(repository, "projectCount"), child_path(json_path, "projectCount"), 0)
    if "timing" in repository:
        check_timing(problems, repository["timing"], child_path(json_path, "timing"))
    if "accuracy" in repository:
        check_accuracy(problems, repository["accuracy"], child_path(json_path, "accuracy"))


def check_repositories(problems, repositories, pins):
    """Checks the list of repositories: non-empty, and each name at most once."""
    if not isinstance(repositories, list) or not repositories:
        add_problem(problems, "$.repositories", "must be a non-empty list")
        return
    seen_names = set()
    for index, repository in enumerate(repositories):
        repository_path = item_path("$.repositories", index)
        check_repository(problems, repository, repository_path, pins)
        name = field(repository, "name") if isinstance(repository, dict) else MISSING
        if isinstance(name, str):
            if name in seen_names:
                add_problem(problems, child_path(repository_path, "name"), f"{name!r} appears more than once")
            seen_names.add(name)


def validate_statistics(data, pins):
    """Returns every problem in the data file as 'JSON path: message'. An empty list means the file is valid."""
    problems = []
    if not check_object(problems, data, "$", TOP_REQUIRED, TOP_OPTIONAL):
        return problems
    check_schema_version(problems, field(data, "schemaVersion"))
    check_collected_on(problems, field(data, "collectedOn"))
    check_text(problems, field(data, "generatedBy"), "$.generatedBy")
    check_text(problems, field(data, "readme"), "$.readme")
    if "tool" in data:
        check_tool(problems, data["tool"])
    if "machine" in data:
        check_machine(problems, data["machine"])
    if "provenance" in data:
        check_provenance(problems, data["provenance"])
    if "repositories" in data:
        check_repositories(problems, data["repositories"], pins)
    return problems


# ---------------------------------------------------------------------------------------------------------------------
# SVG charts. Every chart has an opaque white background, so it reads the same on a light and a dark GitHub theme.
# ---------------------------------------------------------------------------------------------------------------------

CHART_WIDTH = 800
CHART_HEIGHT = 480
PLOT_LEFT = 90
PLOT_RIGHT = 770
PLOT_TOP = 130
PLOT_BOTTOM = 370
BACKGROUND = "#ffffff"
INK = "#1f2328"
MUTED = "#57606a"
GRID = "#d0d7de"
SINGLE_COLOR = "#0550ae"
PARALLEL_COLOR = "#1a7f37"
ACCURACY_COLOR = "#8250df"
FONT = "Helvetica, Arial, sans-serif"
TIMING_MODES = (
    ("single", "single (default run)", SINGLE_COLOR),
    ("parallelAuto", "parallelAuto (--parallel)", PARALLEL_COLOR),
)
METHOD_LABELS = {"msbuild-evaluated": "MSBuild-evaluated", "static-upper-bound": "static upper bound"}


def format_ms(value):
    """Formats a time in milliseconds with one decimal place, the same way everywhere."""
    return f"{value:.1f}"


def format_percent(value):
    """Formats a percentage with one decimal place and a percent sign."""
    return f"{value:.1f}%"


def format_tick(value):
    """Formats an axis tick: a whole number without decimals, anything else with one decimal place."""
    if float(value).is_integer():
        return f"{int(value)}"
    return f"{value:.1f}"


def found_count(accuracy):
    """Returns how many ground-truth projects in the sample were found: the ground truth minus the misses."""
    return accuracy["groundTruthProjects"] - accuracy["missedProjects"]


def found_percent(accuracy):
    """Returns the share of ground-truth projects that were found, as a percentage."""
    return found_count(accuracy) * 100 / accuracy["groundTruthProjects"]


def tick_step(maximum):
    """Returns a round step (1, 2, 2.5 or 5 times a power of ten) that gives about four intervals to the maximum."""
    if maximum <= 0:
        return 1.0
    raw = maximum / 4
    magnitude = 10 ** math.floor(math.log10(raw))
    for multiple in (1, 2, 2.5, 5, 10):
        if raw <= multiple * magnitude:
            return multiple * magnitude
    raise AssertionError("unreachable: the multiples cover one decade")


def axis_scale(maximum):
    """Returns the top of the value axis and its tick values, so that every bar fits under the top."""
    step = tick_step(maximum)
    intervals = max(1, math.ceil(maximum / step))
    ticks = [index * step for index in range(intervals + 1)]
    return ticks[-1], ticks


def value_to_y(value, top):
    """Converts a value on the axis to a vertical position in the SVG."""
    return PLOT_BOTTOM - value / top * (PLOT_BOTTOM - PLOT_TOP)


def group_width(count):
    """Returns the width of one repository's group on the horizontal axis."""
    return (PLOT_RIGHT - PLOT_LEFT) / count


def group_center(index, count):
    """Returns the horizontal centre of the group of bars for one repository."""
    return PLOT_LEFT + (index + 0.5) * group_width(count)


def svg_text_element(x, y, text, size=13, anchor="start", weight="normal", fill=INK):
    """Returns one <text> element with its position, size and colour."""
    return (f'<text x="{x:.1f}" y="{y:.1f}" font-family="{FONT}" font-size="{size}" text-anchor="{anchor}" '
            f'font-weight="{weight}" fill="{fill}">{xml_escape(text)}</text>')


def svg_open(chart_id, title, description):
    """Returns the opening lines of a chart: the root element, its title and description, and the background."""
    return [
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {CHART_WIDTH} {CHART_HEIGHT}" '
        f'width="{CHART_WIDTH}" height="{CHART_HEIGHT}" role="img" aria-labelledby="{chart_id}-title {chart_id}-desc">',
        f'<title id="{chart_id}-title">{xml_escape(title)}</title>',
        f'<desc id="{chart_id}-desc">{xml_escape(description)}</desc>',
        f'<rect x="0" y="0" width="{CHART_WIDTH}" height="{CHART_HEIGHT}" fill="{BACKGROUND}"/>',
        svg_text_element(40, 34, title, size=20, weight="bold"),
    ]


def grid_lines(ticks, top, label_for):
    """Returns the gridlines and tick labels of the value axis, and the baseline under the bars."""
    lines = []
    for tick in ticks:
        y = value_to_y(tick, top)
        lines.append(f'<line x1="{PLOT_LEFT}" y1="{y:.1f}" x2="{PLOT_RIGHT}" y2="{y:.1f}" stroke="{GRID}" '
                     f'stroke-width="1"/>')
        lines.append(svg_text_element(PLOT_LEFT - 10, y + 4, label_for(tick), size=12, anchor="end", fill=MUTED))
    lines.append(f'<line x1="{PLOT_LEFT}" y1="{PLOT_BOTTOM}" x2="{PLOT_RIGHT}" y2="{PLOT_BOTTOM}" stroke="{MUTED}" '
                 f'stroke-width="1"/>')
    return lines


def bar_rect(x, y, width, color):
    """Returns one bar, from its top edge down to the baseline."""
    height = PLOT_BOTTOM - y
    return (f'<rect class="bar" x="{x:.1f}" y="{y:.1f}" width="{width:.1f}" height="{height:.1f}" '
            f'fill="{color}"/>')


def close_chart(lines):
    """Closes the root element and returns the whole chart as text with LF line endings and one final newline."""
    return "\n".join(lines + ["</svg>"]) + "\n"


def timing_description(repositories):
    """States every median of the timing chart in words, so that the chart can be read without its picture."""
    parts = []
    for repository in repositories:
        timing = repository["timing"]
        modes = ", ".join(
            f"{mode} {format_ms(timing[mode]['medianMs'])} milliseconds" for mode, _, _ in TIMING_MODES
        )
        parts.append(f"{repository['name']} ({repository['projectCount']} projects): {modes}")
    return ("Median time in milliseconds of generate, per repository. " + ". ".join(parts) + ".")


def render_timing_svg(data):
    """Returns timing.svg: grouped bars of the median time per repository, for the single and parallelAuto modes."""
    repositories = data["repositories"]
    maximum = max(repo["timing"][mode]["medianMs"] for repo in repositories for mode, _, _ in TIMING_MODES)
    top, ticks = axis_scale(maximum)
    lines = svg_open("timing", "Median time of generate per repository",
                     timing_description(repositories))
    lines.append(svg_text_element(40, 56, "Median of recorded fresh-process runs, in milliseconds. Lower is faster.",
                                  fill=MUTED))
    for position, (_, label, color) in enumerate(TIMING_MODES):
        legend_x = PLOT_LEFT + position * 260
        lines.append(f'<rect class="legend" x="{legend_x}" y="78" width="14" height="14" fill="{color}"/>')
        lines.append(svg_text_element(legend_x + 20, 90, label, size=13))
    lines.extend(grid_lines(ticks, top, format_tick))
    width = group_width(len(repositories))
    bar_width = min(56, width * 0.3)
    gap = 8
    for index, repository in enumerate(repositories):
        center = group_center(index, len(repositories))
        start = center - (2 * bar_width + gap) / 2
        for position, (mode, _, color) in enumerate(TIMING_MODES):
            median = repository["timing"][mode]["medianMs"]
            bar_x = start + position * (bar_width + gap)
            top_y = value_to_y(median, top)
            lines.append(bar_rect(bar_x, top_y, bar_width, color))
            lines.append(svg_text_element(bar_x + bar_width / 2, top_y - 8, format_ms(median), size=12,
                                          anchor="middle"))
        lines.append(svg_text_element(center, PLOT_BOTTOM + 24, repository["name"], size=14, anchor="middle",
                                      weight="bold"))
        lines.append(svg_text_element(center, PLOT_BOTTOM + 42, f"{repository['projectCount']} projects", size=12,
                                      anchor="middle", fill=MUTED))
    return close_chart(lines)


def accuracy_description(repositories):
    """States every share of the accuracy chart in words, with the counts and the method of each repository."""
    parts = []
    for repository in repositories:
        accuracy = repository["accuracy"]
        method = METHOD_LABELS[accuracy["method"]]
        parts.append(f"{repository['name']}: {found_percent(accuracy):.1f} percent "
                     f"({found_count(accuracy)} of {accuracy['groundTruthProjects']} projects found, "
                     f"method {method})")
    return ("Share of the ground-truth projects in the accuracy sample that generate found, per repository. "
            + ". ".join(parts) + ".")


def render_accuracy_svg(data):
    """Returns accuracy.svg: one bar per repository, the share of ground-truth projects that generate found."""
    repositories = data["repositories"]
    top, ticks = 100, [0, 25, 50, 75, 100]
    lines = svg_open("accuracy", "Share of ground-truth projects found by generate",
                     accuracy_description(repositories))
    lines.append(svg_text_element(40, 56, "Share of the ground-truth projects in the accuracy sample that generate "
                                          "found. The method is under each bar.", fill=MUTED))
    lines.extend(grid_lines(ticks, top, lambda tick: f"{tick}%"))
    width = group_width(len(repositories))
    bar_width = min(120, width * 0.45)
    for index, repository in enumerate(repositories):
        accuracy = repository["accuracy"]
        center = group_center(index, len(repositories))
        share = found_percent(accuracy)
        top_y = value_to_y(share, top)
        lines.append(bar_rect(center - bar_width / 2, top_y, bar_width, ACCURACY_COLOR))
        lines.append(svg_text_element(center, top_y - 8, format_percent(share), size=13, anchor="middle"))
        lines.append(svg_text_element(center, PLOT_BOTTOM + 24, repository["name"], size=14, anchor="middle",
                                      weight="bold"))
        lines.append(svg_text_element(center, PLOT_BOTTOM + 42,
                                      f"{found_count(accuracy)} of {accuracy['groundTruthProjects']} found",
                                      size=12, anchor="middle", fill=MUTED))
        lines.append(svg_text_element(center, PLOT_BOTTOM + 58,
                                      f"method: {METHOD_LABELS[accuracy['method']]}", size=12, anchor="middle",
                                      fill=MUTED))
    return close_chart(lines)


# ---------------------------------------------------------------------------------------------------------------------
# Marked blocks. A document holds a <!-- statistics:begin NAME --> line and a <!-- statistics:end NAME --> line for each
# block. Only the lines between a pair are replaced. Everything else in the document is kept byte for byte.
# ---------------------------------------------------------------------------------------------------------------------

BLOCK_NAMES = ("timing-chart", "timing-table", "accuracy-chart", "accuracy-table")
GENERATED_IMAGES = ("timing.svg", "accuracy.svg")
MARKER_PATTERN = re.compile(r"<!-- statistics:(begin|end) ([a-z0-9-]+) -->")
TIMING_HEADERS = ("Repository", "Projects", "Mode", "Median (ms)", "Min (ms)", "Max (ms)", "Runs")
TIMING_RIGHT_ALIGNED = (False, False, False, True, True, True, True)
TIMING_CAPTION = ("Source: `repositories[].timing.<mode>` in `docs/data/statistics.json`: `medianMs` is the charted "
                  "median, with `minMs`, `maxMs` and `runs`. `<mode>` is `single`, `parallelAuto` or `parallel4`. "
                  "Times are in milliseconds.")
ACCURACY_HEADERS = ("Repository", "Method", "Sampled projects", "Ground-truth projects", "Found", "Missed",
                    "Share found", "Sampled projects with a miss", "Control projects with a miss")
ACCURACY_RIGHT_ALIGNED = (False, False, True, True, True, True, True, True, True)
ACCURACY_CAPTION = ("Source: `repositories[].accuracy` in `docs/data/statistics.json`: `groundTruthProjects`, "
                    "`missedProjects` (found is the ground truth minus the misses), `sampledProjects`, "
                    "`projectsWithMiss`, `controlProjectsWithMiss` and `method`. The method is MSBuild-evaluated, or a "
                    "static upper bound, which is estimated from the project files and not evaluated by MSBuild.")


def image_reference(images_dir, document, name):
    """Returns the path from the document's folder to a chart, with forward slashes, as Markdown needs it."""
    relative = os.path.relpath(images_dir.resolve(), document.resolve().parent)
    return f"{Path(relative).as_posix()}/{name}"


def timing_alt_text(repositories):
    """Returns the alt text of the timing chart, which states its main result in words."""
    parts = [f"{repo['name']} {format_ms(repo['timing']['single']['medianMs'])} and "
             f"{format_ms(repo['timing']['parallelAuto']['medianMs'])}" for repo in repositories]
    return ("Median time of generate in milliseconds, single and parallelAuto: " + "; ".join(parts) + ".")


def accuracy_alt_text(repositories):
    """Returns the alt text of the accuracy chart, which states each share and its count."""
    parts = []
    for repo in repositories:
        accuracy = repo["accuracy"]
        parts.append(f"{repo['name']} {format_percent(found_percent(accuracy))} "
                     f"({found_count(accuracy)} of {accuracy['groundTruthProjects']}, "
                     f"{METHOD_LABELS[accuracy['method']]})")
    return "Share of ground-truth projects found by generate: " + "; ".join(parts) + "."


def markdown_table(headers, rows, right_aligned):
    """Returns the lines of a Markdown table: a header row, an alignment row, then one line per row."""
    separators = ["---:" if right else "---" for right in right_aligned]
    lines = ["| " + " | ".join(headers) + " |", "|" + "|".join(separators) + "|"]
    lines.extend("| " + " | ".join(row) + " |" for row in rows)
    return lines


def timing_table_lines(repositories):
    """Returns the timing table block: its source caption, a blank line, and one row per repository and mode."""
    rows = []
    for repo in repositories:
        for mode in MODES:
            summary = repo["timing"][mode]
            rows.append([repo["name"], str(repo["projectCount"]), mode, format_ms(summary["medianMs"]),
                         format_ms(summary["minMs"]), format_ms(summary["maxMs"]), str(summary["runs"])])
    return [TIMING_CAPTION, ""] + markdown_table(TIMING_HEADERS, rows, TIMING_RIGHT_ALIGNED)


def accuracy_table_lines(repositories):
    """Returns the accuracy table block: its source caption, a blank line, and one row per repository."""
    rows = []
    for repo in repositories:
        accuracy = repo["accuracy"]
        rows.append([repo["name"], METHOD_LABELS[accuracy["method"]], str(accuracy["sampledProjects"]),
                     str(accuracy["groundTruthProjects"]), str(found_count(accuracy)), str(accuracy["missedProjects"]),
                     format_percent(found_percent(accuracy)), str(accuracy["projectsWithMiss"]),
                     str(accuracy["controlProjectsWithMiss"])])
    return [ACCURACY_CAPTION, ""] + markdown_table(ACCURACY_HEADERS, rows, ACCURACY_RIGHT_ALIGNED)


def build_blocks(data, images_dir, document):
    """Returns the lines of every block name, for one document, with image paths relative to that document."""
    repositories = data["repositories"]
    timing_reference = image_reference(images_dir, document, "timing.svg")
    accuracy_reference = image_reference(images_dir, document, "accuracy.svg")
    return {
        "timing-chart": [f"![{timing_alt_text(repositories)}]({timing_reference})"],
        "timing-table": timing_table_lines(repositories),
        "accuracy-chart": [f"![{accuracy_alt_text(repositories)}]({accuracy_reference})"],
        "accuracy-table": accuracy_table_lines(repositories),
    }


def scan_markers(lines, label):
    """Finds the marker pairs of one document. Returns (pairs, problems); pairs maps a name to its two line indexes."""
    pairs = {}
    problems = []
    seen = set()
    open_name = None
    open_index = None
    for index, line in enumerate(lines):
        match = MARKER_PATTERN.fullmatch(line.strip())
        if match is None:
            continue
        kind, name = match.groups()
        where = f"{label}:{index + 1}"
        if name not in BLOCK_NAMES:
            add_problem(problems, where, f"unknown statistics block {name!r}; the blocks are {', '.join(BLOCK_NAMES)}")
        elif kind == "begin":
            if open_name is not None:
                add_problem(problems, where,
                            f"begin {name} while block {open_name} (line {open_index + 1}) is still open")
            elif name in seen:
                add_problem(problems, where, f"duplicate block {name!r}: it is already in this document")
            else:
                seen.add(name)
                open_name, open_index = name, index
        elif name != open_name:
            open_note = f" (block {open_name} is open)" if open_name is not None else ""
            add_problem(problems, where, f"end {name} does not close an open block{open_note}")
        else:
            pairs[name] = (open_index, index)
            open_name = None
    if open_name is not None:
        add_problem(problems, f"{label}:{open_index + 1}", f"begin {open_name} has no end marker")
    if not seen and not problems:
        add_problem(problems, label, "has no statistics block: the document must hold at least one marker pair")
    return pairs, problems


def replace_blocks(text, pairs, blocks):
    """Returns the text with the lines between each marker pair replaced. The marker lines and all other lines stay."""
    lines = text.split("\n")
    result = []
    position = 0
    for name, (begin, end) in sorted(pairs.items(), key=lambda item: item[1][0]):
        result.extend(lines[position:begin + 1])
        result.extend(blocks[name])
        position = end
    result.extend(lines[position:])
    return "\n".join(result)


def display_path(path):
    """Returns a path relative to the repository when it is inside it, so messages are short and the same everywhere."""
    try:
        return path.resolve().relative_to(REPO_ROOT).as_posix()
    except ValueError:
        return path.as_posix()


def plan_document(path, data, images_dir):
    """Returns (new text, problems) for one document. Nothing is written here."""
    label = display_path(path)
    try:
        with open(path, encoding="utf-8", newline="") as handle:
            text = handle.read()
    except OSError as error:
        return None, [f"{label}: cannot be read ({error.strerror})"]
    pairs, problems = scan_markers(text.split("\n"), label)
    if problems:
        return None, problems
    return replace_blocks(text, pairs, build_blocks(data, images_dir, path)), []


def plan_run(data, documents, images_dir):
    """Returns (files, problems): each generated file as (path, text), and the reasons the run is refused."""
    files = [
        (images_dir / "timing.svg", render_timing_svg(data)),
        (images_dir / "accuracy.svg", render_accuracy_svg(data)),
    ]
    problems = []
    for document in documents:
        text, document_problems = plan_document(document, data, images_dir)
        problems.extend(document_problems)
        if text is not None:
            files.append((document, text))
    return files, problems


def load_json_file(path, label):
    """Reads one JSON file. Returns (value, None), or (None, message) when the file is missing or not JSON."""
    try:
        with open(path, encoding="utf-8") as handle:
            return json.load(handle), None
    except OSError as error:
        return None, f"{label}: cannot be read ({error.strerror})"
    except json.JSONDecodeError as error:
        return None, f"{label}: not valid JSON at line {error.lineno}, column {error.colno}: {error.msg}"


def parse_arguments(argv):
    """Reads the command line. The documents default to the two statistics documents."""
    parser = argparse.ArgumentParser(description="Render the benchmark statistics: charts, tables and --check.")
    parser.add_argument("--check", action="store_true", help="write nothing; exit 1 when a generated file differs")
    parser.add_argument("--data", type=Path, default=DEFAULT_DATA, help="the statistics data file")
    parser.add_argument("--fixtures", type=Path, default=DEFAULT_FIXTURES, help="the pins in fixtures.json")
    parser.add_argument("--images", type=Path, default=DEFAULT_IMAGES, help="the folder for the SVG charts")
    parser.add_argument("--document", type=Path, action="append", default=None, help="a document with marker pairs")
    args = parser.parse_args(argv)
    if args.document is None:
        args.document = list(DEFAULT_DOCUMENTS)
    return args


def read_bytes_or_none(path):
    """Returns the bytes of a file, or None when it does not exist."""
    return path.read_bytes() if path.is_file() else None


def write_text_file(path, text):
    """Writes a text file as UTF-8 with LF line endings, creating its folder when needed."""
    path.parent.mkdir(parents=True, exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(text)


def report_problems(problems, heading):
    """Prints a refusal on standard error: a heading, then every problem, each with its location."""
    print(f"error: {heading}", file=sys.stderr)
    for problem in problems:
        print(f"  {problem}", file=sys.stderr)


def report_missing_data(args):
    """Handles a run without a data file: a clear message, and an exit status that depends on --check."""
    generated = [name for name in GENERATED_IMAGES if (args.images / name).is_file()]
    if not args.check:
        print(f"error: {DATA_LABEL} does not exist yet, so there is no measured data to render. Nothing was written.",
              file=sys.stderr)
        return EXIT_REFUSED
    if generated:
        folder = display_path(args.images)
        print(f"error: {DATA_LABEL} does not exist yet, but {', '.join(generated)} exists in {folder}; "
              "a generated file cannot be checked without its data.", file=sys.stderr)
        return EXIT_REFUSED
    print(f"{DATA_LABEL} does not exist yet and no generated file exists: nothing to check.")
    return EXIT_OK


def report_differences(files):
    """Prints each generated file whose bytes differ from what the data would produce, and returns the exit status."""
    differing = [path for path, text in files if read_bytes_or_none(path) != text.encode("utf-8")]
    for path in differing:
        print(f"differs: {display_path(path)}")
    if differing:
        return EXIT_DIFFERS
    print("up to date: every generated file matches the data")
    return EXIT_OK


def main(argv):
    """Runs the renderer and returns the exit status."""
    args = parse_arguments(argv)
    if not args.data.is_file():
        return report_missing_data(args)
    data, error = load_json_file(args.data, display_path(args.data))
    if error is not None:
        print(f"error: {error}", file=sys.stderr)
        return EXIT_REFUSED
    pins, error = load_json_file(args.fixtures, display_path(args.fixtures))
    if error is not None:
        print(f"error: {error}", file=sys.stderr)
        return EXIT_REFUSED
    problems = validate_statistics(data, pins)
    if problems:
        report_problems(problems, f"{DATA_LABEL} is refused; nothing was written:")
        return EXIT_REFUSED
    files, problems = plan_run(data, args.document, args.images)
    if problems:
        report_problems(problems, "a document is refused; nothing was written:")
        return EXIT_REFUSED
    if args.check:
        return report_differences(files)
    for path, text in files:
        write_text_file(path, text)
        print(f"wrote {display_path(path)}")
    return EXIT_OK


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
